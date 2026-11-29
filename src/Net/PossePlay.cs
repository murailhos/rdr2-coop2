// Shared mission feel (the score, the completion card, the posse tether, a greet or a whistle).
// Pure: the game side is src/Mod/PosseSync.cs. Notices are NoticeKind.Atmosphere.
// "music <seq> <EVENT>" the host's current piece, played on the guest only.
// "recap <MISSION> <seconds> <cents> <honor> <kills> <heads> <GOLD|SILVER|BRONZE>"
// "say <0 greet, 1 antagonize, 2 whistle>"
using System;
using System.Globalization;
using System.Text;

namespace RDR2Coop.Net
{
    public static class PossePlay
    {
        public const float WarnMetres = 75f;   // RDO's "return to the mission area" starts here
        public const int WarnMs = 10000;       // then the guest is set back on their horse beside the host
        public const int ShowMs = 14000;       // the completion card stays up about as long as Online's
        public const int HeadBone = 21030;     // SKEL_Head

        public static bool Warn(bool mission, float metres) =>
            mission && metres > WarnMetres && metres < 20000f;

        public static bool BringBack(bool mission, float metres, long warnedMs) =>
            Warn(mission, metres) && warnedMs >= WarnMs;

        public static int SecondsLeft(long warnedMs)
        {
            int left = (int)((WarnMs - warnedMs + 999) / 1000);
            return left < 0 ? 0 : left;
        }

        // The piece the guest should be hearing. saloon1's script uses the SAL1_ names.
        // Every other mission is asked for by its own script name plus a stem. The game
        // ignores a name it does not have, so a miss does not start the wrong score.
        public static string Music(string mission, int checkpoint, bool combat, bool ended)
        {
            if (string.IsNullOrEmpty(mission)) return null;
            if (mission.Equals("saloon1", StringComparison.OrdinalIgnoreCase))
            {
                if (ended) return "SAL1_STOP";
                if (combat) return "SAL1_FIGHT";
                return "SAL1_START";
            }
            string stem = mission.ToUpperInvariant();
            if (!Token(stem)) return null;
            if (ended) return stem + "_STOP";
            if (combat) return stem + "_FIGHT";
            if (checkpoint <= 0) return stem + "_START";
            return stem + "_" + checkpoint.ToString(CultureInfo.InvariantCulture);
        }

        public static string MusicLine(int seq, string ev) =>
            "music " + seq.ToString(CultureInfo.InvariantCulture) + " " + ev;

        public static bool TryMusic(string text, out int seq, out string ev)
        {
            seq = 0;
            ev = null;
            var f = (text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (f.Length != 3 || f[0] != "music") return false;
            if (!int.TryParse(f[1], NumberStyles.None, CultureInfo.InvariantCulture, out seq) || seq < 0 || seq > 1000000) return false;
            if (!Token(f[2])) return false;
            ev = f[2];
            return true;
        }

        public struct Recap
        {
            public string Mission;
            public int Seconds, Cents, Honor, Kills, Heads;
            public string Rank;
        }

        // Online's three ranks, from the clock and whether a shot was a headshot.
        public static string Rank(int seconds, int heads)
        {
            if (seconds > 0 && seconds <= 12 * 60 && heads >= 1) return "GOLD";
            if (seconds > 0 && seconds <= 20 * 60) return "SILVER";
            return "BRONZE";
        }

        public static string RecapLine(Recap r)
        {
            string mission = string.IsNullOrEmpty(r.Mission) ? "STORY" : r.Mission.ToUpperInvariant();
            if (!Token(mission)) mission = "STORY";
            string rank = r.Rank ?? Rank(r.Seconds, r.Heads);
            if (rank != "GOLD" && rank != "SILVER" && rank != "BRONZE") rank = Rank(r.Seconds, r.Heads);
            return string.Format(CultureInfo.InvariantCulture, "recap {0} {1} {2} {3} {4} {5} {6}",
                mission, Clamp(r.Seconds, 0, 86400), Clamp(r.Cents, -10000000, 10000000), Clamp(r.Honor, -99, 99),
                Clamp(r.Kills, 0, 999), Clamp(r.Heads, 0, 999), rank);
        }

        public static bool TryRecap(string text, out Recap r)
        {
            r = new Recap();
            var f = (text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (f.Length != 8 || f[0] != "recap" || !Token(f[1])) return false;
            if (f[7] != "GOLD" && f[7] != "SILVER" && f[7] != "BRONZE") return false;
            int seconds, cents, honor, kills, heads;
            if (!Num(f[2], out seconds) || !Num(f[3], out cents) || !Num(f[4], out honor) || !Num(f[5], out kills) || !Num(f[6], out heads)) return false;
            if (seconds < 0 || seconds > 86400 || kills < 0 || kills > 999 || heads < 0 || heads > kills) return false;
            if (cents < -10000000 || cents > 10000000 || honor < -99 || honor > 99) return false;
            r.Mission = f[1];
            r.Seconds = seconds;
            r.Cents = cents;
            r.Honor = honor;
            r.Kills = kills;
            r.Heads = heads;
            r.Rank = f[7];
            return true;
        }

        // 0 greet, 1 antagonize, 2 the horse whistle (an animation, not a speech line).
        public static readonly string[] Talk = { "GENERIC_HOWS_IT_GOING", "GENERIC_CURSE_MED", "" };

        public static string SayLine(int index) =>
            index >= 0 && index < Talk.Length ? "say " + index.ToString(CultureInfo.InvariantCulture) : null;

        public static int ParseSay(string text)
        {
            var f = (text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (f.Length != 2 || f[0] != "say") return -1;
            int i;
            if (!int.TryParse(f[1], NumberStyles.None, CultureInfo.InvariantCulture, out i) || i < 0 || i >= Talk.Length) return -1;
            return i;
        }

        public const float ReloadMetres = 45f;     // one tick: a checkpoint put her back, not a horse's stride
        public const int ReloadHoldMs = 8000;      // the script vanishing for less than this is a reload, not the end
        public const float WithHostMetres = 30f;   // after a shared cutscene the guest has to be this close, and in it

        public struct Fail
        {
            public bool Failed;   // the mission failed; false is a checkpoint move that kept the same attempt
            public string Mission;
            public int Checkpoint;
            public float X, Y, Z, Heading;
        }

        // The guest is in her mission when this session is up and her game says so: the mission flag on her
        // player, or a live objective. This game's own story flag is not hers.
        public static bool InMission(bool connected, bool hostInMission, bool hasObjective) =>
            connected && (hostInMission || hasObjective);

        // After a shared cutscene: not in it yet, or still left where the scene started.
        public static bool MustJoin(bool afterCutscene, bool inMission, float metresFromHost) =>
            afterCutscene && (!inMission || metresFromHost > WithHostMetres);

        public static bool Pull(bool afterCutscene, float metresFromHost) =>
            afterCutscene && metresFromHost > WithHostMetres && metresFromHost < 20000f;

        public static bool IsReload(float jumpedMetres) =>
            jumpedMetres >= ReloadMetres && jumpedMetres < 20000f;

        // Who is speaking on the host, so the other games move those mouths.
        // "lips <arthur 0|1> <count> <model> <x> <y> <z> ..." up to four companions.
        // "cap <sentence>" is the subtitle on her screen for that same line.
        public struct Speaker
        {
            public uint Model;
            public float X, Y, Z;
        }

        public const int LipsMax = 4;

        public static string LipsLine(bool player, Speaker[] who)
        {
            int n = who == null ? 0 : who.Length;
            if (n > LipsMax) n = LipsMax;
            var sb = new StringBuilder();
            sb.Append("lips ");
            sb.Append(player ? '1' : '0');
            sb.Append(' ');
            sb.Append(n.ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < n; i++)
            {
                sb.Append(' ');
                sb.Append(who[i].Model.ToString(CultureInfo.InvariantCulture));
                sb.Append(' ');
                sb.Append(who[i].X.ToString("0.0", CultureInfo.InvariantCulture));
                sb.Append(' ');
                sb.Append(who[i].Y.ToString("0.0", CultureInfo.InvariantCulture));
                sb.Append(' ');
                sb.Append(who[i].Z.ToString("0.0", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        public static bool TryLips(string text, out bool player, out Speaker[] who)
        {
            player = false;
            who = null;
            var p = (text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length < 3 || p[0] != "lips" || (p[1] != "0" && p[1] != "1")) return false;
            int n;
            if (!Num(p[2], out n) || n < 0 || n > LipsMax || p.Length != 3 + n * 4) return false;
            var list = new Speaker[n];
            for (int i = 0; i < n; i++)
            {
                int b = 3 + i * 4;
                uint model;
                float x, y, z;
                if (!uint.TryParse(p[b], NumberStyles.Integer, CultureInfo.InvariantCulture, out model) || model == 0) return false;
                if (!Flt(p[b + 1], out x) || !Flt(p[b + 2], out y) || !Flt(p[b + 3], out z)) return false;
                list[i] = new Speaker { Model = model, X = x, Y = y, Z = z };
            }
            player = p[1] == "1";
            who = list;
            return true;
        }

        // A dialogue label (SAL1_RIDE_LN1) is not the sentence. The game turns that key into the line.
        public static bool IsLabelKey(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length < 3 || s.Length > 80) return false;
            bool under = false, space = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '_') under = true;
                else if (c == ' ') space = true;
                else if (c == ':' || c == '.' || c == ',' || c == '\'' || c == '?' || c == '!') return false;
            }
            return under && !space;
        }

        // raw is what the speech native returned. resolved is that key turned into words.
        public static string Spoken(string raw, string resolved)
        {
            if (IsLabelKey(raw)) return CaptionLine(resolved);
            return CaptionLine(raw);
        }

        // The sentence under the ride. Markup and a label key (SAL1_RIDE_LN1) are not a caption.
        public static string CaptionLine(string sentence)
        {
            string s = Plain(sentence);
            if (!Sentence(s)) return null;
            return "cap " + s;
        }

        public static bool TryCaption(string text, out string sentence)
        {
            sentence = null;
            if (text == null || !text.StartsWith("cap ")) return false;
            string s = Plain(text.Substring(4));
            if (!Sentence(s)) return false;
            sentence = s;
            return true;
        }

        static string Plain(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < text.Length && sb.Length < 180; i++)
            {
                char c = text[i];
                if (c == '~')
                {
                    int j = text.IndexOf('~', i + 1);
                    if (j < 0) break;
                    i = j;
                    continue;
                }
                if (c == '<' || c == '>' || c == '\r' || c == '\n' || c == '|') continue;
                if (c < ' ') continue;
                sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        static bool Sentence(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length < 2 || s.Length > 180) return false;
            if (s == "NULL") return false;
            bool space = false, lower = false, underscore = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == ' ') space = true;
                else if (c == '_') underscore = true;
                else if (c >= 'a' && c <= 'z') lower = true;
            }
            if (underscore && !space) return false;
            return space || lower || s.Length <= 12;
        }

        public static string FailLine(bool failed, string mission, int checkpoint, float x, float y, float z, float heading)
        {
            string name = string.IsNullOrEmpty(mission) ? "STORY" : mission.ToUpperInvariant();
            if (!Token(name)) name = "STORY";
            int cp = checkpoint < -1 ? -1 : checkpoint > 63 ? 63 : checkpoint;
            heading = heading % 360f;
            if (heading < 0f) heading += 360f;
            return string.Format(CultureInfo.InvariantCulture, "fail {0} {1} {2} {3:0.0} {4:0.0} {5:0.0} {6:0.0}",
                failed ? 1 : 0, name, cp, ClampF(x), ClampF(y), ClampF(z), heading);
        }

        public static bool TryFail(string text, out Fail f)
        {
            f = new Fail();
            var p = (text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length != 8 || p[0] != "fail" || (p[1] != "0" && p[1] != "1") || !Token(p[2])) return false;
            int cp;
            float x, y, z, h;
            if (!Num(p[3], out cp) || cp < -1 || cp > 63) return false;
            if (!Flt(p[4], out x) || !Flt(p[5], out y) || !Flt(p[6], out z) || !Flt(p[7], out h)) return false;
            if (h < 0f || h > 360f) return false;
            f.Failed = p[1] == "1";
            f.Mission = p[2];
            f.Checkpoint = cp;
            f.X = x;
            f.Y = y;
            f.Z = z;
            f.Heading = h;
            return true;
        }

        static bool Token(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length > 48) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (!(c >= 'A' && c <= 'Z') && !(c >= 'a' && c <= 'z') && !(c >= '0' && c <= '9') && c != '_') return false;
            }
            return true;
        }

        static bool Num(string s, out int v) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v);

        static bool Flt(string s, out float v) =>
            float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !float.IsNaN(v) && Math.Abs(v) <= 20000f;

        static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;

        static float ClampF(float v)
        {
            if (float.IsNaN(v)) return 0f;
            if (v < -20000f) return -20000f;
            if (v > 20000f) return 20000f;
            return v;
        }
    }
}
