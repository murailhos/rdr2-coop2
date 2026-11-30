// The order a Quiet Time objective is allowed to move on a guest's card.
// The host's script has reported "Find Lenny" and then "Go to Lenny". Go is
// the earlier step. A line that would walk the card backwards is kept back.
using System;

namespace RDR2Coop.Net
{
    public static class StoryBeat
    {
        public const int Mount = 10, Ride = 20, Bar = 30, GoLenny = 40, FindLenny = 50, Later = 60;
        public const float SearchRadius = 28f;   // the yellow search around Lenny, in metres

        // The snow prologue. A second player moved into it, or out of it, is the
        // fail Tankerace hit: the volume belongs to one Arthur.
        public static bool SnowScript(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string s = name.Trim();
            int sp = s.IndexOf(' ');
            if (sp > 0) s = s.Substring(0, sp);
            return s.Equals("winter1", StringComparison.OrdinalIgnoreCase)
                || s.Equals("winter2", StringComparison.OrdinalIgnoreCase)
                || s.Equals("winter4", StringComparison.OrdinalIgnoreCase);
        }

        // Colter and the Adler ranch snow. Valentine and Horseshoe are far from this box.
        public static bool Colter(Vec3 p) =>
            p.X > -1800f && p.X < -900f && p.Y > 2100f && p.Y < 2800f && p.Z > 250f;

        public static bool Blocked(string localScript, string hostScript, Vec3 hostPos) =>
            SnowScript(localScript) || SnowScript(hostScript) || Colter(hostPos);

        public static int Rank(string line)
        {
            if (string.IsNullOrEmpty(line)) return 0;
            string s = line.ToLowerInvariant();
            if (s.Contains("mount")) return Mount;
            if (s.Contains("bar")) return Bar;
            if (s.Contains("go") && s.Contains("lenny")) return GoLenny;
            if (s.Contains("find") && s.Contains("lenny")) return FindLenny;
            if (s.Contains("valentine") || s.Contains("ride")) return Ride;
            return Later;
        }

        // shown is the sentence already on the card. sawGo becomes true once
        // "Go to Lenny" itself has been the script's line, so Find may follow it.
        public static string Next(string shown, string line, ref bool sawGo)
        {
            if (string.IsNullOrEmpty(line)) return shown ?? "";
            int r = Rank(line);
            int have = Rank(shown);
            if (r == FindLenny && !sawGo) return "Go to Lenny";
            if (r == GoLenny) sawGo = true;
            if (have > 0 && r > 0 && r < have && r < Later) return string.IsNullOrEmpty(shown) ? line : shown;
            return line;
        }
    }
}
