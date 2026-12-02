// Real bullets with their damage set to 0 (0.9.0-beta.8.7). A stand-in's shot used to be a
// muzzle flash and one borrowed sound. SHOOT_SINGLE_BULLET_BETWEEN_COORDS makes the game's
// own bullet with the weapon's own sound, tracer and impact, at 0 damage: nothing here is
// hurt by it, so the owner's game stays the only source of damage.
using System;
using RDR2.Math;
using RDR2.Native;
using RDR2Coop.Net;

namespace RDR2Coop.Mod
{
    sealed class Gunfire
    {
        public static float BulletSpeed = -1f;
        const int IntervalMs = 90;
        const int MaxQueued = 12;

        int _pending;
        long _nextMs;
        readonly Random _rng = new Random();

        public void Add(int shots)
        {
            if (shots <= 0) return;
            _pending = Math.Min(_pending + shots, MaxQueued);
        }

        public void Clear() => _pending = 0;

        public void Tick(int ped, uint weapon, Vector3 target, float spread, long now)
        {
            if (_pending <= 0 || now < _nextMs || !Peds.Exists(ped)) return;
            if (MissionProbe.RestartHold || MissionProbe.EntityHold || MissionProbe.HostQuiet
                || MissionProbe.InMissionScene || MissionProbe.ReleaseTick)
            {
                Clear();
                return;
            }
            _pending--;
            _nextMs = now + IntervalMs;
            int gun = WEAPON.GET_CURRENT_PED_WEAPON_ENTITY_INDEX(ped, 0);
            int muzzle = Peds.Exists(gun) ? ENTITY.GET_ENTITY_BONE_INDEX_BY_NAME(gun, "Gun_Muzzle") : -1;
            var from = muzzle >= 0 ? ENTITY.GET_WORLD_POSITION_OF_ENTITY_BONE(gun, muzzle)
                                   : Peds.Position(ped) + new Vector3(0f, 0f, 1.4f);
            if (spread > 0f)
                target += new Vector3((float)(_rng.NextDouble() * 2 - 1) * spread,
                                      (float)(_rng.NextDouble() * 2 - 1) * spread,
                                      (float)(_rng.NextDouble() * 2 - 1) * spread * 0.5f);
            MISC.SHOOT_SINGLE_BULLET_BETWEEN_COORDS(from, target, 0, true, weapon, ped, true, false, BulletSpeed, false);
        }

        public static Vector3 HipFireTarget(Vec3 position, float heading) =>
            CoopScript.ToGame(position + new Vec3((float)-Math.Sin(heading * Math.PI / 180.0), (float)Math.Cos(heading * Math.PI / 180.0), 0f) * 30f + new Vec3(0, 0, 1.2f));
    }
}
