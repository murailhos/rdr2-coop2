// Story cutscenes are anim scenes, and MissionProbe already reports those.
// The game's own cutscene player (IS_CUTSCENE_PLAYING, 0xD3C2E180A40F031E) is not
// in ScriptHookRDR2 build Feb 9 2023. Calling it aborts the game with
// "Can't find native" on the first tick, so it is not called.
namespace RDR2Coop.Mod
{
    static class CutsceneGate
    {
        public static bool GameCutscene() => false;
    }
}
