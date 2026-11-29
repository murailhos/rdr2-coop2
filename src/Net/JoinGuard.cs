// Connecting, and a guest taking the host's story, both wait while an intro or
// a story cutscene is on. A loading fade by itself is not a cutscene.
namespace RDR2Coop.Net
{
    public static class JoinGuard
    {
        public static bool Wait(bool storyAnimScene, bool gameCutscene) => storyAnimScene || gameCutscene;
    }
}
