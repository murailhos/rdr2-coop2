// Partners' names over their heads (0.8.0, Visuals.Names): the same face and size as
// an enRage name card, with honorable or dishonorable under it from their own Arthur.
// Not during story cutscenes, nor while the screen is faded.
using System;
using System.Collections.Generic;
using System.Drawing;
using RDR2.Math;
using RDR2.Native;
using RDR2Coop.Net;

namespace RDR2Coop.Mod
{
    static class NameTags
    {
        public static unsafe void Draw(IDictionary<byte, Puppet> puppets, Func<byte, string> nameOf, Vector3 me, Func<byte, byte> honorOf)
        {
            if (puppets.Count == 0 || MissionProbe.InMissionScene || Cutscenes.Playing || CAM.IS_SCREEN_FADED_OUT() || CAM.IS_SCREEN_FADING_OUT() || CAM.IS_SCREEN_FADING_IN()) return;
            bool settle = MissionProbe.EntityHold || MissionProbe.RestartHold || MissionProbe.HostQuiet;
            foreach (var kv in puppets)
            {
                var p = kv.Value;
                if (!p.Exists) continue;
                if (!settle && PED._IS_THIS_MODEL_A_HORSE(p.PedModel)) continue;
                var at = p.Position + new Vector3(0f, 0f, 1.15f);   // the same height as an enRage name card
                float d = at.DistanceTo(me);
                if (d > NameTag.Range || !ENTITY.IS_ENTITY_ON_SCREEN(p.Handle)) continue;
                float x = 0f, y = 0f;
                if (!GRAPHICS.GET_SCREEN_COORD_FROM_WORLD_COORD(at, &x, &y)) continue;
                if (MissionAssist.CardShown && y < MissionAssist.CardTop) continue;   // the card owns this band of the screen
                string name = NameTag.Clean(nameOf(kv.Key));
                if (name.Length == 0) continue;
                // $title, the face enRage uses on its name cards. GameFont=No keeps the plain face.
                Ui.Text(name, Ui.Mid(x, name, 0.32f), y, 0.32f, Color.FromArgb(235, 240, 225, 200), Ui.TitleFont);
                string trait = HonorTag.Trait(honorOf != null ? honorOf(kv.Key) : (byte)0);
                if (trait.Length > 0)
                    Ui.Text(trait, Ui.Mid(x, trait, 0.26f), y + 0.018f, 0.26f, Color.FromArgb(230, 196, 168, 120), Ui.TitleFont);
            }
        }
    }
}
