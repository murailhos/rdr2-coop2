// The line under a partner's name: how their Arthur stands with the law and the folk.
// RDR2 keeps that rank in global 11170, about -8 (lowest) to 8 (highest). It rides
// on the end of the player state. An older packet has no byte, which is 0 here and
// draws no line. A real rank of 0 (neither) is packed as 9, so the two stay apart.
namespace RDR2Coop.Net
{
    public static class HonorTag
    {
        public const int Global = 11170;

        public static byte Pack(int honor)
        {
            int r = honor < -8 ? -8 : honor > 8 ? 8 : honor;
            return (byte)(r + 9);
        }

        public static string Trait(byte packed)
        {
            if (packed == 0) return "";
            int r = packed - 9;
            if (r >= 1) return "honorable";
            if (r <= -1) return "dishonorable";
            return "";
        }
    }
}
