// Who has readied for a mission, on the party packet the mission already uses.
// One player can start. Two or more wait until every one of them has readied.
using System.Collections.Generic;

namespace RDR2Coop.Net
{
    public sealed class MissionReady
    {
        readonly HashSet<byte> _ids = new HashSet<byte>();

        public void Reset() => _ids.Clear();

        public bool Has(byte id) => id != 0 && _ids.Contains(id);

        /// <summary>True the first time this player readies.</summary>
        public bool Mark(byte id)
        {
            if (id == 0) return false;
            return _ids.Add(id);
        }

        /// <summary>Alone, or every listed player has readied. A 0 id is not a player.</summary>
        public bool CanStart(IEnumerable<byte> players)
        {
            var ids = new List<byte>();
            if (players != null)
                foreach (var id in players)
                    if (id != 0 && !ids.Contains(id)) ids.Add(id);
            if (ids.Count <= 1) return true;
            foreach (var id in ids)
                if (!_ids.Contains(id)) return false;
            return true;
        }
    }
}
