// Listens to the default speakers and writes 40 ms of 16 kHz mono into a ring
// the game opened. This is the whole mix, not a dialogue bus. This process is
// not the game. If the audio engine faults, the game keeps running.
// Args: the game's process id. Exits when that process does.
using System;
using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Threading;
using RDR2Coop.Net;

namespace RDR2Coop.SpeechHear
{
    static class Program
    {
        const int Rate = SpeechPace.Rate;
        const int Frame = SpeechPace.Frame;
        const int MapBytes = SpeechPace.MapBytes;
        const int Loopback = 0x00020000;
        const int ClsCtxAll = 23;

        static int Main(string[] args)
        {
            int pid;
            if (args.Length < 1 || !int.TryParse(args[0], out pid)) return 2;
            Process game;
            try { game = Process.GetProcessById(pid); }
            catch (Exception) { return 2; }
            MemoryMappedFile map;
            try { map = MemoryMappedFile.OpenExisting("RDR2CoopSpeech"); }
            catch (Exception) { return 3; }
            using (map)
            using (var view = map.CreateViewAccessor(0, MapBytes))
            {
                Capture(game, view);
            }
            return 0;
        }

        static void Capture(Process game, MemoryMappedViewAccessor view)
        {
            CoInitializeEx(IntPtr.Zero, 0);
            object clientObj = null, capObj = null, devObj = null;
            IntPtr fmt = IntPtr.Zero;
            try
            {
                var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                int hr = en.GetDefaultAudioEndpoint(0, 0, out devObj);
                if (hr != 0) hr = en.GetDefaultAudioEndpoint(0, 1, out devObj);
                if (hr != 0 || devObj == null) return;
                var dev = (IMMDevice)devObj;
                var iid = typeof(IAudioClient).GUID;
                hr = dev.Activate(ref iid, ClsCtxAll, IntPtr.Zero, out clientObj);
                var client = clientObj as IAudioClient;
                if (hr != 0 || client == null) return;
                hr = client.GetMixFormat(out fmt);
                if (hr != 0 || fmt == IntPtr.Zero) return;
                int rate, channels;
                bool ieee;
                if (!Describe(fmt, out rate, out channels, out ieee)) return;
                hr = client.Initialize(0, Loopback, 1000000, 0, fmt, IntPtr.Zero);
                if (hr != 0) return;
                var capId = typeof(IAudioCaptureClient).GUID;
                hr = client.GetService(ref capId, out capObj);
                var cap = capObj as IAudioCaptureClient;
                if (hr != 0 || cap == null) return;
                if (client.Start() != 0) return;
                view.Write(8, SpeechPace.Magic);
                var src = new float[4096];
                int srcN = 0;
                double pos = 0;
                var frame = new short[Frame];
                int frameN = 0;
                double step = rate / (double)Rate;
                int seq = 0;
                while (!game.HasExited)
                {
                    int armed = view.ReadInt32(0);
                    int packet;
                    if (cap.GetNextPacketSize(out packet) != 0) { Thread.Sleep(10); continue; }
                    if (packet <= 0) { Thread.Sleep(4); continue; }
                    IntPtr data;
                    int frames, flags;
                    if (cap.GetBuffer(out data, out frames, out flags, out _, out _) != 0) { Thread.Sleep(4); continue; }
                    bool silent = (flags & 2) != 0 || data == IntPtr.Zero;
                    if (armed == 0) { srcN = 0; pos = 0; frameN = 0; }
                    for (int i = 0; armed != 0 && i < frames; i++)
                    {
                        float mono = 0;
                        for (int c = 0; c < channels; c++)
                        {
                            if (silent) continue;
                            mono += ieee ? ReadF(data, (i * channels + c) * 4) : ReadS(data, (i * channels + c) * 2) / 32768f;
                        }
                        mono /= channels;
                        if (SpeechPace.Feed(src, ref srcN, ref pos, step, mono, frame, ref frameN))
                        {
                            var pcm = new byte[Frame * 2];
                            Buffer.BlockCopy(frame, 0, pcm, 0, pcm.Length);
                            seq++;
                            if (seq == 0) seq = 1;
                            Publish(view, seq, pcm);
                        }
                    }
                    cap.ReleaseBuffer(frames);
                }
                try { client.Stop(); } catch (Exception) { }
            }
            catch (Exception) { }
            finally
            {
                if (fmt != IntPtr.Zero) Marshal.FreeCoTaskMem(fmt);
                Release(capObj);
                Release(clientObj);
                Release(devObj);
                CoUninitialize();
            }
        }

        static void Publish(MemoryMappedViewAccessor view, int seq, byte[] pcm)
        {
            int index = (seq - 1) % SpeechPace.Slots;
            if (index < 0) index += SpeechPace.Slots;
            int at = 16 + index * SpeechPace.SlotBytes;
            view.WriteArray(at + 8, pcm, 0, pcm.Length);
            view.Write(at + 4, pcm.Length);
            view.Write(at, seq);
            view.Write(4, seq);
        }

        static void Release(object o) { if (o != null) try { Marshal.ReleaseComObject(o); } catch (Exception) { } }

        static bool Describe(IntPtr fmt, out int rate, out int channels, out bool ieee)
        {
            rate = 0;
            channels = 0;
            ieee = false;
            short tag = Marshal.ReadInt16(fmt, 0);
            channels = Marshal.ReadInt16(fmt, 2);
            rate = Marshal.ReadInt32(fmt, 4);
            short bits = Marshal.ReadInt16(fmt, 14);
            short extra = Marshal.ReadInt16(fmt, 16);
            if (channels < 1 || channels > 8 || rate < 8000 || rate > 192000) return false;
            if (tag == 3) { ieee = true; return true; }
            if (tag == 1) return bits == 16;
            if (tag == -2 && extra >= 22)
            {
                int sub = Marshal.ReadInt32(fmt, 24);
                if (sub == 3) { ieee = true; return true; }
                return sub == 1 && bits == 16;
            }
            return false;
        }

        static unsafe float ReadF(IntPtr p, int o) => *(float*)((byte*)p + o);
        static unsafe short ReadS(IntPtr p, int o) => *(short*)((byte*)p + o);

        [DllImport("ole32.dll")] static extern int CoInitializeEx(IntPtr reserved, uint coinit);
        [DllImport("ole32.dll")] static extern void CoUninitialize();

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class MMDeviceEnumeratorCom { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int flow, int state, out object devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, [MarshalAs(UnmanagedType.IUnknown)] out object device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid id, int cls, IntPtr activation, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        }

        [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioClient
        {
            [PreserveSig] int Initialize(int shareMode, int flags, long buffer, long period, IntPtr format, IntPtr session);
            [PreserveSig] int GetBufferSize(out int frames);
            [PreserveSig] int GetStreamLatency(out long latency);
            [PreserveSig] int GetCurrentPadding(out int padding);
            [PreserveSig] int IsFormatSupported(int shareMode, IntPtr format, out IntPtr closest);
            [PreserveSig] int GetMixFormat(out IntPtr format);
            [PreserveSig] int GetDevicePeriod(out long def, out long min);
            [PreserveSig] int Start();
            [PreserveSig] int Stop();
            [PreserveSig] int Reset();
            [PreserveSig] int SetEventHandle(IntPtr handle);
            [PreserveSig] int GetService(ref Guid id, [MarshalAs(UnmanagedType.IUnknown)] out object service);
        }

        [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioCaptureClient
        {
            [PreserveSig] int GetBuffer(out IntPtr data, out int frames, out int flags, out long devicePos, out long qpc);
            [PreserveSig] int ReleaseBuffer(int frames);
            [PreserveSig] int GetNextPacketSize(out int frames);
        }
    }
}
