// enRage names on partners' screens (NoticeKind.Names). The host's enRage gives a name,
// and (when it has one) a background title and a grudge line. Those used to be flattened
// into the name. A line on the wire is "id=Name|title|grudge"; a name alone stays "id=Name",
// which is what older notices already were. No game calls.
using System;
using System.Collections.Generic;
using System.Text;

namespace RDR2Coop.Net
{
    public struct NemesisPlate
    {
        public string Name;
        public string Trait;    // background title: "Ex Navy"
        public string Grudge;   // why they remember you

        public string TraitLine
        {
            get
            {
                string t = Trait ?? "", g = Grudge ?? "";
                if (t.Length > 0 && g.Length > 0) return t + ", " + g;
                return t.Length > 0 ? t : g;
            }
        }
    }

    public static class NemesisTag
    {
        public const int MaxName = 32, MaxTrait = 48, MaxGrudge = 72;

        // nameOf is what rdr2coop.nameOf returns (a name, or name/title/grudge split by a
        // new line or a |). tagOf is rdr2coop.tagOf when the patch keeps the subtitle apart.
        public static NemesisPlate From(string nameOf, string tagOf)
        {
            var nameParts = Split(nameOf);
            var tagParts = Split(tagOf);
            var plate = new NemesisPlate
            {
                Name = Clip(nameParts.Count > 0 ? nameParts[0] : "", MaxName),
                Trait = Clip(nameParts.Count > 1 ? nameParts[1] : "", MaxTrait),
                Grudge = Clip(nameParts.Count > 2 ? nameParts[2] : "", MaxGrudge),
            };
            if (tagParts.Count > 0 && plate.Trait.Length == 0) plate.Trait = Clip(tagParts[0], MaxTrait);
            if (tagParts.Count > 1 && plate.Grudge.Length == 0) plate.Grudge = Clip(tagParts[1], MaxGrudge);
            else if (tagParts.Count == 1 && plate.Trait.Length > 0 && plate.Grudge.Length == 0 && nameParts.Count > 1)
                plate.Grudge = Clip(tagParts[0], MaxGrudge);
            return plate;
        }

        public static string Line(ushort id, NemesisPlate plate)
        {
            string name = plate.Name ?? "", trait = plate.Trait ?? "", grudge = plate.Grudge ?? "";
            if (name.Length == 0 && trait.Length == 0 && grudge.Length == 0) return null;
            var body = new StringBuilder(name);
            if (trait.Length > 0 || grudge.Length > 0) body.Append('|').Append(trait);
            if (grudge.Length > 0) body.Append('|').Append(grudge);
            return id + "=" + body;
        }

        public static bool TryParse(string line, out ushort id, out NemesisPlate plate)
        {
            id = 0;
            plate = default(NemesisPlate);
            if (string.IsNullOrEmpty(line)) return false;
            int eq = line.IndexOf('=');
            if (eq <= 0 || !ushort.TryParse(line.Substring(0, eq), out id)) return false;
            var parts = Split(line.Substring(eq + 1));
            plate.Name = parts.Count > 0 ? parts[0] : "";
            plate.Trait = parts.Count > 1 ? parts[1] : "";
            plate.Grudge = parts.Count > 2 ? parts[2] : "";
            return plate.Name.Length > 0 || plate.Trait.Length > 0;
        }

        // Whole lines only, under the notice's byte cap, so a cut never lands in the middle of a name.
        public static string Fit(IList<string> lines, int maxBytes)
        {
            var kept = new List<string>();
            int used = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                if (string.IsNullOrEmpty(lines[i])) continue;
                int n = Encoding.UTF8.GetByteCount(lines[i]) + (kept.Count > 0 ? 1 : 0);
                if (used + n > maxBytes) break;
                kept.Add(lines[i]);
                used += n;
            }
            return string.Join("\n", kept);
        }

        static List<string> Split(string raw)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(raw)) return list;
            foreach (var piece in raw.Replace("\r", "").Split(new[] { '\n', '|' }, StringSplitOptions.None))
            {
                string s = (piece ?? "").Replace("~", "").Trim();
                if (s.Length > 0) list.Add(s);
                if (list.Count == 3) break;
            }
            return list;
        }

        static string Clip(string s, int max) => s == null ? "" : s.Length > max ? s.Substring(0, max) : s;

        // One notice holds about a street of full cards. A town is several notices,
        // assembled on the other side. A notice with no header is the old single page.
        public static List<string> Pages(IList<string> lines, int epoch, int maxBytes)
        {
            const int headerRoom = 24;
            int budget = maxBytes > headerRoom + 8 ? maxBytes - headerRoom : 8;
            var groups = new List<List<string>>();
            var cur = new List<string>();
            int used = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i];
                if (string.IsNullOrEmpty(line)) continue;
                int n = Encoding.UTF8.GetByteCount(line);
                if (n > budget) continue;
                int withBreak = n + (cur.Count > 0 ? 1 : 0);
                if (cur.Count > 0 && used + withBreak > budget)
                {
                    groups.Add(cur);
                    cur = new List<string>();
                    used = 0;
                    withBreak = n;
                }
                cur.Add(line);
                used += withBreak;
            }
            if (cur.Count > 0 || groups.Count == 0) groups.Add(cur);
            var pages = new List<string>(groups.Count);
            for (int i = 0; i < groups.Count; i++)
            {
                var body = new StringBuilder();
                body.Append('@').Append(epoch).Append('/').Append(groups.Count).Append('/').Append(i + 1);
                for (int k = 0; k < groups[i].Count; k++) body.Append('\n').Append(groups[i][k]);
                pages.Add(body.ToString());
            }
            return pages;
        }

        public static bool TryPage(string text, out int epoch, out int total, out int index, out List<string> rows)
        {
            epoch = 0;
            total = 1;
            index = 1;
            rows = new List<string>();
            if (string.IsNullOrEmpty(text)) return true;
            var lines = text.Replace("\r", "").Split('\n');
            int start = 0;
            if (lines.Length > 0 && lines[0].Length > 0 && lines[0][0] == '@')
            {
                var bits = lines[0].Substring(1).Split('/');
                if (bits.Length != 3 || !int.TryParse(bits[0], out epoch) || !int.TryParse(bits[1], out total) || !int.TryParse(bits[2], out index)
                    || total < 1 || index < 1 || index > total)
                    return false;
                start = 1;
            }
            for (int i = start; i < lines.Length; i++)
                if (!string.IsNullOrEmpty(lines[i])) rows.Add(lines[i]);
            return true;
        }
    }

    // Puts a paged name notice back together. A dropped page keeps the cards already showing.
    public sealed class NameBook
    {
        int _epoch = -1, _total;
        readonly Dictionary<int, List<string>> _parts = new Dictionary<int, List<string>>();

        public bool Add(string text, out Dictionary<ushort, NemesisPlate> ready)
        {
            ready = null;
            if (!NemesisTag.TryPage(text, out int epoch, out int total, out int index, out var rows)) return false;
            if (epoch != _epoch || total != _total)
            {
                _epoch = epoch;
                _total = total;
                _parts.Clear();
            }
            _parts[index] = rows;
            if (_parts.Count < _total) return false;
            ready = new Dictionary<ushort, NemesisPlate>();
            for (int i = 1; i <= _total; i++)
            {
                if (!_parts.TryGetValue(i, out var part)) { ready = null; return false; }
                for (int k = 0; k < part.Count; k++)
                    if (NemesisTag.TryParse(part[k], out ushort id, out var plate)) ready[id] = plate;
            }
            _parts.Clear();
            return true;
        }
    }
}
