// The speech fallback's timing. The listener used to keep one 40 ms frame.
// A game tick that arrived late read only the newest one and the player
// glued that onto the previous word, which is the chopped line. Eight frames
// stay in the map, and a missing frame becomes silence instead of a jump.
using System;
using System.Collections.Generic;

namespace RDR2Coop.Net
{
    public static class SpeechPace
    {
        public const int Rate = 16000;
        public const int Frame = 640;                         // 40 ms
        public const int Slots = 12;                          // 480 ms, longer than a slow tick
        public const int SlotBytes = 8 + Frame * 2;
        public const int MapBytes = 16 + Slots * SlotBytes;
        public const int Magic = 0x534C4838;                  // the ring, not the old one-slot map

        // How many published frames the ring no longer holds.
        public static int Dropped(uint lastRead, uint writeSeq)
        {
            if (lastRead == 0 || writeSeq == lastRead) return 0;
            uint behind = writeSeq - lastRead;
            if (behind > 100000u) return 0;                   // the counter went backwards
            if (behind <= (uint)Slots) return 0;
            return (int)(behind - (uint)Slots);
        }

        // The first sequence the ring can still return.
        public static uint Resume(uint lastRead, uint writeSeq)
        {
            int lost = Dropped(lastRead, writeSeq);
            if (lost <= 0) return lastRead + 1;
            return writeSeq - (uint)Slots + 1;
        }

        // One mono sample in. The window slides, so a full buffer keeps the
        // unread tail instead of throwing the sentence away.
        // True when frame just filled. The caller copies it before the next call,
        // because the next sample starts again at the front of the same buffer.
        public static bool Feed(float[] src, ref int n, ref double pos, double step, float sample, short[] frame, ref int frameN)
        {
            if (n >= src.Length) Compact(src, ref n, ref pos);
            if (n >= src.Length)
            {
                int drop = src.Length / 2;
                if (drop < 1) drop = 1;
                Array.Copy(src, drop, src, 0, n - drop);
                n -= drop;
                pos = 0;
            }
            src[n++] = sample;
            while (pos + 1 < n && frameN < Frame)
            {
                int i0 = (int)pos;
                float t = (float)(pos - i0);
                float s = src[i0] * (1f - t) + src[i0 + 1] * t;
                if (s > 1f) s = 1f;
                else if (s < -1f) s = -1f;
                frame[frameN++] = (short)(s * 32767f);
                pos += step;
                if (frameN == Frame) { frameN = 0; return true; }
            }
            return false;
        }

        public static void Compact(float[] src, ref int n, ref double pos)
        {
            int drop = (int)pos;
            if (drop <= 0) return;
            if (drop > n) drop = n;
            if (drop <= 0) return;
            Array.Copy(src, drop, src, 0, n - drop);
            n -= drop;
            pos -= drop;
        }

        // A missing frame is silence. Silence does not move a mouth.
        public static bool Silent(byte[] pcm)
        {
            if (pcm == null || pcm.Length == 0) return true;
            for (int i = 0; i < pcm.Length; i++) if (pcm[i] != 0) return false;
            return true;
        }

        public static bool MoveMouth(bool haveFrame, bool silent) => haveFrame && !silent;
    }

    // Plays frames in order. One or two missing frames become silence of that
    // length. A longer hole is counted and skipped, so a stall cannot pile up.
    public sealed class SpeechPlay
    {
        public const int Prime = 4;
        public const int Fill = 4;
        readonly SortedDictionary<uint, byte[]> _q = new SortedDictionary<uint, byte[]>();
        uint _next;
        bool _primed;
        public int Filled;
        public int Gaps;
        /// <summary>Frames jumped on the last Take. A hole longer than Fill. Zero when the take was in order or a short silence.</summary>
        public int LastSkip;

        public int Waiting => _q.Count;

        public void Reset()
        {
            _q.Clear();
            _next = 0;
            _primed = false;
            Filled = 0;
            Gaps = 0;
        }

        public void Push(uint seq, byte[] pcm)
        {
            if (pcm == null || pcm.Length < 2) return;
            // Already played, or left behind. A late copy is not the line again.
            if (_primed && seq < _next) return;
            _q[seq] = pcm;
            while (_q.Count > 24)
            {
                uint oldest = 0;
                foreach (uint k in _q.Keys) { oldest = k; break; }
                _q.Remove(oldest);
            }
        }

        // waited: the playback thread has given the next frame time to arrive.
        public byte[] Take(bool waited)
        {
            LastSkip = 0;
            if (!_primed)
            {
                if (_q.Count < Prime && !waited) return null;
                if (_q.Count == 0) return null;
                _primed = true;
                foreach (uint k in _q.Keys) { _next = k; break; }
            }
            byte[] got;
            if (_q.TryGetValue(_next, out got))
            {
                _q.Remove(_next);
                _next++;
                return got;
            }
            if (!waited || _q.Count == 0) return null;
            uint ahead = 0;
            foreach (uint k in _q.Keys) { ahead = k; break; }
            if (ahead < _next)
            {
                _q.Remove(ahead);
                return null;
            }
            uint miss = ahead - _next;
            if (miss >= 1 && miss <= (uint)Fill)
            {
                Filled++;
                _next++;
                return new byte[SpeechPace.Frame * 2];
            }
            LastSkip = miss > 100000u ? 0 : (int)miss;
            Gaps += LastSkip;
            _next = ahead;
            _q.TryGetValue(_next, out got);
            _q.Remove(_next);
            _next++;
            return got;
        }
    }
}
