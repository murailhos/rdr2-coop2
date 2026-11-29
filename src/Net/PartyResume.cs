// A guest who drops and comes back gets a new player id. The host's mission
// party is still the same one, so "already in this party" must not swallow the
// invite, and ids that left the roster must not stay members.
using System.Collections.Generic;

namespace RDR2Coop.Net
{
    public static class PartyResume
    {
        // Members who are still on the roster, apart from the host. Order kept, duplicates dropped.
        public static List<byte> StillHere(IEnumerable<byte> members, ICollection<byte> roster, byte hostId)
        {
            var keep = new List<byte>();
            if (members == null || roster == null) return keep;
            var seen = new HashSet<byte>();
            foreach (var id in members)
            {
                if (id == 0 || id == hostId || !roster.Contains(id) || !seen.Add(id)) continue;
                keep.Add(id);
            }
            return keep;
        }

        // True when this invite should be accepted. A member already in this party ignores the repeat
        // the host sends on every roster change. A guest whose session was cleared (they reconnected)
        // is not a member any more, so the same party id is a new join. Party id 0 is not a party.
        public static bool AcceptInvite(bool member, uint have, uint invite) =>
            invite != 0 && (!member || have != invite);
    }
}
