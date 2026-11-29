// Yellow objective markers while a story mission is running. The mission-start
// table (MissionMarkers) is empty then: each mission keeps its markers on the
// map as blips. The host reads only blips the game's own list hands back
// (never a guessed handle: that scan crashed the game) and sends the same
// "x y z" lines the start markers already use.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RDR2Coop.Net
{
    public static class MissionBlips
    {
        // Styles whose icon is the yellow mission objective. Enemy, shop and
        // companion styles are not in here, so they are never sent.
        public static readonly string[] YellowStyles =
        {
            "BLIP_STYLE_OBJECTIVE", "BLIP_STYLE_OBJECTIVE_MINOR",
            "BLIP_STYLE_OBJECTIVE_VOL_ROUND", "BLIP_STYLE_OBJECTIVE_VOL_BOX",
            "BLIP_STYLE_UPCOMING_OBJECTIVE", "BLIP_STYLE_LOOT_OBJECTIVE",
            "BLIP_STYLE_CHALLENGE_OBJECTIVE", "BLIP_STYLE_NEUTRAL_OBJECTIVE",
            "BLIP_STYLE_MISSION",
        };

        public const float DedupMetres = 3f;
        public const float CampMetres = 30f;
        const float WorldLimit = 20000f;

        public struct Seen
        {
            public int Handle;
            public bool Ours;     // a marker this mod drew (a ping, a race, a copy): not the mission's
            public bool Route;    // this pin is the yellow line on the host's map
            public Vec3 Position;
        }

        // The markers worth sending: not ours, a real map point, one per spot,
        // the nearest few, then in a stable order so the list only changes when a marker moves or goes.
        // lineOnly: a yellow dot on someone at camp is not the line. When any pin is the line, only those go.
        public static List<Objective> Choose(IEnumerable<Seen> seen, Vec3 near, float radius, bool lineOnly = false)
        {
            var picked = new List<Objective>();
            if (seen == null) return picked;
            bool anyLine = false;
            if (lineOnly)
                foreach (var s in seen) if (s.Route) { anyLine = true; break; }
            foreach (var s in seen.OrderBy(s => Vec3.Distance(Snap(s.Position), near)))
            {
                if (s.Handle == 0 || s.Ours) continue;
                if (lineOnly && anyLine && !s.Route) continue;
                var at = Snap(s.Position);
                if (!Usable(at)) continue;
                if (picked.Any(o => Vec3.Distance(o.Position, at) <= DedupMetres)) continue;
                picked.Add(new Objective { Position = at, Radius = radius });
                if (picked.Count == Objective.Max) break;
            }
            return picked.OrderBy(o => o.Position.X).ThenBy(o => o.Position.Y).ThenBy(o => o.Position.Z).ToList();
        }

        public static bool Usable(Vec3 p) => Ok(p.X) && Ok(p.Y) && Ok(p.Z) && (p.X != 0f || p.Y != 0f);

        // A camp dot with no yellow line on it. One that carries the line stays, even on Dutch at camp.
        public static bool CampDot(Vec3 at, bool route, Vec3[] camps)
        {
            if (route || camps == null) return false;
            for (int i = 0; i < camps.Length; i++)
                if (Vec3.Distance(at, camps[i]) <= CampMetres) return true;
            return false;
        }

        // A marker handle the game hands back is the slot in the high bits. 0 is not one.
        public static int Slot(int handle) => handle == 0 ? -1 : (int)((uint)handle >> 8);

        // Two live markers in one array: the byte gap divided by the slot gap is the object size.
        // Anything else (the same slot, a gap that is not a whole object, a size no marker object has) is rejected.
        public static bool TryStride(long first, int firstSlot, long second, int secondSlot, out int stride)
        {
            stride = 0;
            if (first < 0x10000 || second < 0x10000 || firstSlot < 0 || secondSlot < 0 || firstSlot == secondSlot) return false;
            long slots = (long)secondSlot - firstSlot;
            long bytes = second - first;
            if (bytes % slots != 0) return false;
            long size = bytes / slots;
            if (size < 0x40 || size > 0x2000) return false;
            long basis = first - (long)firstSlot * size;
            if (basis < 0x10000 || basis + (long)secondSlot * size != second) return false;
            stride = (int)size;
            return true;
        }

        // Where both blocks hold the same 4-byte value, or -1. Markers of one style share that style's hash.
        public static int SharedU32(byte[] a, byte[] b, uint value)
        {
            if (a == null || b == null || value == 0) return -1;
            int n = a.Length < b.Length ? a.Length : b.Length;
            for (int i = 0; i + 4 <= n; i += 4)
                if (BitConverter.ToUInt32(a, i) == value && BitConverter.ToUInt32(b, i) == value) return i;
            return -1;
        }

        // Where the two markers keep a position. step 4 is packed floats. step 8 is one float
        // per 8-byte slot. shifted means both stored positions are the world position minus
        // one shared origin, so the caller adds that origin back.
        public static bool TryPos(byte[] a, float ax, float ay, float az, byte[] b, float bx, float by, float bz, float tol, out int at, out int step, out bool shifted)
        {
            at = -1;
            step = 4;
            shifted = false;
            if (a == null || b == null || tol < 0f) return false;
            at = SharedFloat3(a, ax, ay, az, b, bx, by, bz, tol);
            if (at >= 0) return true;
            at = SharedFloat2(a, ax, ay, b, bx, by, tol);
            if (at >= 0) return true;
            step = 8;
            at = SharedFloatStep(a, ax, ay, b, bx, by, 8, tol);
            if (at >= 0) return true;
            float dx = bx - ax, dy = by - ay;
            if (dx > 1f || dx < -1f || dy > 1f || dy < -1f)
            {
                step = 4;
                at = SharedDelta(a, b, dx, dy, 4, tol);
                if (at >= 0) { shifted = true; return true; }
                step = 8;
                at = SharedDelta(a, b, dx, dy, 8, tol);
                if (at >= 0) { shifted = true; return true; }
            }
            step = 4;
            return false;
        }

        // x at i, y at i + step. step 4 is the packed pair SharedFloat2 already finds.
        public static int SharedFloatStep(byte[] a, float ax, float ay, byte[] b, float bx, float by, int step, float tol)
        {
            if (a == null || b == null || tol < 0f || step < 4) return -1;
            int n = a.Length < b.Length ? a.Length : b.Length;
            for (int i = 0; i + step + 4 <= n; i += 4)
            {
                float axd = BitConverter.ToSingle(a, i) - ax, ayd = BitConverter.ToSingle(a, i + step) - ay;
                float bxd = BitConverter.ToSingle(b, i) - bx, byd = BitConverter.ToSingle(b, i + step) - by;
                if (axd <= tol && axd >= -tol && ayd <= tol && ayd >= -tol
                    && bxd <= tol && bxd >= -tol && byd <= tol && byd >= -tol) return i;
            }
            return -1;
        }

        // Same offset, but the stored numbers differ by the world difference. A sector origin
        // subtracted from both still leaves that difference.
        public static int SharedDelta(byte[] a, byte[] b, float dx, float dy, int step, float tol)
        {
            if (a == null || b == null || tol < 0f || step < 4) return -1;
            int n = a.Length < b.Length ? a.Length : b.Length;
            for (int i = 0; i + step + 4 <= n; i += 4)
            {
                float ddx = BitConverter.ToSingle(b, i) - BitConverter.ToSingle(a, i) - dx;
                float ddy = BitConverter.ToSingle(b, i + step) - BitConverter.ToSingle(a, i + step) - dy;
                if (ddx <= tol && ddx >= -tol && ddy <= tol && ddy >= -tol) return i;
            }
            return -1;
        }

        // Where each block holds its own x, y at the same offset. The game often rewrites z
        // (ground height, or 0) before we can read the marker we just made.
        public static int SharedFloat2(byte[] a, float ax, float ay, byte[] b, float bx, float by, float tol)
        {
            if (a == null || b == null || tol < 0f) return -1;
            int n = a.Length < b.Length ? a.Length : b.Length;
            for (int i = 0; i + 8 <= n; i += 4)
            {
                float axd = BitConverter.ToSingle(a, i) - ax, ayd = BitConverter.ToSingle(a, i + 4) - ay;
                float bxd = BitConverter.ToSingle(b, i) - bx, byd = BitConverter.ToSingle(b, i + 4) - by;
                if (axd <= tol && axd >= -tol && ayd <= tol && ayd >= -tol
                    && bxd <= tol && bxd >= -tol && byd <= tol && byd >= -tol) return i;
            }
            return -1;
        }

        // Where each block holds its own x, y, z, at the same offset, or -1.
        public static int SharedFloat3(byte[] a, float ax, float ay, float az, byte[] b, float bx, float by, float bz, float tol)
        {
            if (a == null || b == null || tol < 0f) return -1;
            int n = a.Length < b.Length ? a.Length : b.Length;
            for (int i = 0; i + 12 <= n; i += 4)
                if (Near(a, i, ax, ay, az, tol) && Near(b, i, bx, by, bz, tol)) return i;
            return -1;
        }

        static bool Near(byte[] buf, int i, float x, float y, float z, float tol)
        {
            float dx = BitConverter.ToSingle(buf, i) - x, dy = BitConverter.ToSingle(buf, i + 4) - y, dz = BitConverter.ToSingle(buf, i + 8) - z;
            return dx <= tol && dx >= -tol && dy <= tol && dy >= -tol && dz <= tol && dz >= -tol;
        }

        static Vec3 Snap(Vec3 p) => new Vec3(Snap(p.X), Snap(p.Y), Snap(p.Z));

        static float Snap(float v) => (float)Math.Round(v, 1);

        static bool Ok(float v) => !float.IsNaN(v) && !float.IsInfinity(v) && Math.Abs(v) <= WorldLimit;
    }
}
