// When a follower's own game already has the person the owner's stream sends (same model,
// same spot), the follower binds that ped as the copy instead of deleting it and spawning
// a new one (0.9.0-beta.8.6). Pure: the game side gathers the candidates.
using System.Collections.Generic;

namespace RDR2Coop.Net
{
    public struct AdoptCandidate
    {
        public int Handle;
        public uint Model;
        public Vec3 Position;
    }

    public static class Adoption
    {
        public const float MaxDistance = 5f;

        public static int Pick(IReadOnlyList<AdoptCandidate> cands, uint model, Vec3 at)
        {
            int best = 0;
            float bestD = MaxDistance;
            if (cands == null) return 0;
            foreach (var c in cands)
            {
                if (c.Handle == 0 || c.Model != model) continue;
                float d = Vec3.Distance(c.Position, at);
                if (d <= bestD) { best = c.Handle; bestD = d; }
            }
            return best;
        }
    }
}
