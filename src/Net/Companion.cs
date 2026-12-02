// Companion play (0.9.0-beta.8.6). Every game pairs guests to mission companions the same
// way, so the wire only carries the name.
using System.Collections.Generic;

namespace RDR2Coop.Net
{
    public static class Companion
    {
        public static List<KeyValuePair<byte, int>> Assign(IReadOnlyList<byte> guests, IReadOnlyList<int> companions)
        {
            var g = new List<byte>();
            var c = new List<int>();
            if (guests != null) g.AddRange(guests);
            if (companions != null) c.AddRange(companions);
            g.Sort();
            c.Sort();
            var pairs = new List<KeyValuePair<byte, int>>(System.Math.Min(g.Count, c.Count));
            for (int i = 0; i < g.Count && i < c.Count; i++) pairs.Add(new KeyValuePair<byte, int>(g[i], c[i]));
            return pairs;
        }
    }
}
