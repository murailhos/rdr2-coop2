// The wanted score on the end of the state packet. The area owner's score is
// what the other game shows, including a clear. A higher score this game
// already booked is left alone.
namespace RDR2Coop.Net
{
    public static class WantedShare
    {
        public const float PursuitMetres = 40f;

        public static byte Pack(int score)
        {
            if (score <= 0) return 0;
            return score >= 255 ? (byte)255 : (byte)score;
        }

        // mirrored is the score we last copied from them, or -1 before the first copy.
        public static int Next(int mine, int owners, bool known, int mirrored)
        {
            if (!known) return mine;
            if (owners < 0) owners = 0;
            if (owners > 255) owners = 255;
            if (mine < 0) mine = 0;
            if (mirrored < 0 || mine > mirrored) return mine > owners ? mine : owners;
            return owners;
        }

        // Lawmen and witnesses on the other screen follow this byte. A clear, an
        // older packet that never sent it, and a story mission do not start a chase.
        public static bool Chase(bool known, int score, bool story) =>
            known && !story && score > 0;
    }
}
