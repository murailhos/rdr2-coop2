// Copies that brawl (0.9.0-beta.8.7, [Gameplay] Brawling). While this game shows someone
// else's area, our melee defence drops to 0 so a copy's swing connects for show. The
// owner's game is still the only one that decides the hurt.
using RDR2.Native;

namespace RDR2Coop.Mod
{
    static class Melee
    {
        static bool _lowered;

        public static void Tick(bool foreignArea)
        {
            if (MissionProbe.RestartHold || MissionProbe.EntityHold || MissionProbe.HostQuiet
                || MissionProbe.InMissionScene || MissionProbe.ReleaseTick)
                return;
            if (foreignArea == _lowered) return;
            _lowered = foreignArea;
            PLAYER._SET_PLAYER_DEFENSE_MODIFIER(PLAYER.PLAYER_ID(), 1f, foreignArea ? 0f : 1f);
            CoopScript.Log(foreignArea ? "brawling: copies' fists land for show; the hurt comes from the owner's game"
                                       : "brawling: our own area, our NPCs' fists are real again");
        }

        public static void Clear() => Tick(false);
    }
}
