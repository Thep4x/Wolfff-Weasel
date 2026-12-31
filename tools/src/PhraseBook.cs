using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace RimeBar
{
    internal sealed class PhraseBook
    {
        public const string All = "全部";
        public const int MaxPosition = 99;
        public static readonly string[] BuiltIn = { "Git", "颜文字", "其他" };
        private static readonly HashSet<string> Faces = new HashSet<string>(
            new[] { "ywz", "qaq", "qwq", "awa", "owo", "orz", "tvt" }, StringComparer.OrdinalIgnoreCase);
        private const string GroupTag = "# wolfff-group\t";
        private const string ItemTag = "# wolfff-item\t";
        private const string PosTag = "# wolfff-pos\t";
        public readonly List<string> Groups = new List<string>(BuiltIn);
        public List<PhraseItem> Items { get; private set; }
        public readonly string Issue;
        private readonly string header;

        public static string DefaultGroup(string code, string text)
        {
            if (code.Equals("gi", StringComparison.OrdinalIgnoreCase) || text.StartsWith("git ")) return "Git";
            return Faces.Contains(code) ? "颜文字" : "其他";
        }

        public static string Key(string code, string text) { return code + "\t" + text; }
        public static bool ValidName(string name)
        {
            return !string.IsNullOrWhiteSpace(name) && name == name.Trim() && name.Length <= 32 &&
                name != All && name != "自动归类" && !name.Any(char.IsControl);
        }

        private string ResolveGroup(string name)
        {
            string existing = Groups.FirstOrDefault(g => g.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (existing != null) return existing;
            Groups.Add(name);
            return name;
        }

        // Metadata stays in Rime's comment header. Each data row keeps the standard three fields.
        public PhraseBook(string data)
        {
            string raw, issue;
            Items = DataStore.LoadPhrases(data, out raw, out issue);
            var manual = new Dictionary<string, string>();
            var positions = new Dictionary<string, int>();
            var comments = new StringBuilder();
            foreach (string line in raw.TrimEnd('\n').Split('\n'))
            {
                if (line.StartsWith(GroupTag, StringComparison.Ordinal))
                {
                    string group = line.Substring(GroupTag.Length).Trim();
                    if (!ValidName(group)) { if (issue == null) issue = "词表包含无效分组名。"; }
                    else ResolveGroup(group);
                }
                else if (line.StartsWith(ItemTag, StringComparison.Ordinal))
                {
                    string[] fields = line.Substring(ItemTag.Length).Split('\t');
                    string group = fields.Length > 0 ? fields[0].Trim() : "";
                    if (fields.Length != 3 || !ValidName(group) || string.IsNullOrWhiteSpace(fields[1]) || string.IsNullOrWhiteSpace(fields[2]))
                    {
                        if (issue == null) issue = "分组标记格式错误。";
                        continue;
                    }
                    manual[Key(fields[1], fields[2])] = ResolveGroup(group);
                }
                else if (line.StartsWith(PosTag, StringComparison.Ordinal))
                {
                    string[] fields = line.Substring(PosTag.Length).Split('\t');
                    int pos;
                    if (fields.Length != 3 || string.IsNullOrWhiteSpace(fields[0]) || string.IsNullOrWhiteSpace(fields[1]) ||
                        !int.TryParse(fields[2].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out pos) || pos < 1)
                    {
                        if (issue == null) issue = "位置标记格式错误。";
                        continue;
                    }
                    positions[Key(fields[0], fields[1])] = pos;
                }
                else comments.Append(line).Append('\n');
            }
            header = comments.ToString().TrimEnd('\r', '\n');
            Issue = issue;
            foreach (var item in Items)
            {
                string group;
                item.Group = manual.TryGetValue(Key(item.Code, item.Text), out group) ? group : DefaultGroup(item.Code, item.Text);
            }
            foreach (var code in Items.GroupBy(x => x.Code))
            {
                var used = new HashSet<int>();
                int next = 1;
                foreach (var item in code.OrderByDescending(x => x.Weight))
                {
                    int explicitPos;
                    int pos = positions.TryGetValue(Key(item.Code, item.Text), out explicitPos) && explicitPos >= 1 && !used.Contains(explicitPos)
                        ? explicitPos
                        : next;
                    while (used.Contains(pos)) pos++;
                    item.Position = pos;
                    used.Add(pos);
                    while (used.Contains(next)) next++;
                }
            }
        }

        private static bool HasNonDensePositions(IEnumerable<PhraseItem> codeItems)
        {
            int expected = 0;
            foreach (var item in codeItems.OrderBy(x => x.Position))
            {
                if (item.Position != ++expected) return true;
            }
            return false;
        }

        public bool HasCustomPositions()
        {
            return Items.GroupBy(x => x.Code).Any(HasNonDensePositions);
        }

        public string Format(HashSet<string> export)
        {
            var selected = Items.Where(x => export == null || export.Contains(x.Group)).ToList();
            // Never export private comments or metadata belonging to excluded groups.
            const string endMarker = "# 此行之后不要再写注释";
            bool keepMarker = export == null && header.EndsWith(endMarker, StringComparison.Ordinal);
            string prefix = keepMarker ? header.Substring(0, header.Length - endMarker.Length).TrimEnd('\r', '\n') : header;
            var meta = new StringBuilder(export == null ? prefix : "# Rime table\n# coding: utf-8");
            foreach (string group in Groups)
                if (!BuiltIn.Contains(group) && (export == null || export.Contains(group)))
                {
                    if (meta.Length > 0) meta.Append('\n');
                    meta.Append(GroupTag).Append(group);
                }
            foreach (var item in selected)
                if (item.Group != DefaultGroup(item.Code, item.Text))
                {
                    if (meta.Length > 0) meta.Append('\n');
                    meta.Append(ItemTag).Append(item.Group).Append('\t').Append(Key(item.Code, item.Text));
                }
            foreach (var code in selected.GroupBy(x => x.Code))
            {
                if (!HasNonDensePositions(code)) continue;
                foreach (var item in code.OrderBy(x => x.Position))
                {
                    if (meta.Length > 0) meta.Append('\n');
                    meta.Append(PosTag).Append(Key(item.Code, item.Text)).Append('\t')
                        .Append(item.Position.ToString(CultureInfo.InvariantCulture));
                }
            }
            if (keepMarker)
            {
                if (meta.Length > 0) meta.Append('\n');
                meta.Append(endMarker);
            }
            return DataStore.FormatPhrases(selected, meta.ToString());
        }

        public void Sort()
        {
            Items = Items.GroupBy(x => x.Code).SelectMany(g => g.OrderBy(x => x.Position)).ToList();
        }

        private static void AssignWeights(List<PhraseItem> order)
        {
            order.Sort(delegate(PhraseItem a, PhraseItem b) { return a.Position.CompareTo(b.Position); });
            int top = Math.Max(100, order.Count);
            for (int i = 0; i < order.Count; i++) order[i].Weight = top - i;
        }

        private static void ShiftCollisions(List<PhraseItem> peers, int startPos)
        {
            int slot = startPos;
            foreach (var p in peers)
            {
                if (p.Position < slot) continue;
                if (p.Position == slot)
                {
                    p.Position++;
                    slot++;
                }
                else break;
            }
        }

        private static void ShiftCollisionsUp(List<PhraseItem> peers, int targetPos)
        {
            int slot = targetPos;
            for (int i = peers.Count - 1; i >= 0; i--)
            {
                if (peers[i].Position > slot) continue;
                if (peers[i].Position == slot)
                {
                    peers[i].Position--;
                    slot--;
                }
                else break;
            }
        }

        private static void CompactAfterRemoval(List<PhraseItem> peers, int removedPos)
        {
            int slot = removedPos;
            foreach (var p in peers)
            {
                if (p.Position < slot) continue;
                if (p.Position == slot + 1)
                {
                    p.Position = slot;
                    slot++;
                }
                else break;
            }
            AssignWeights(peers);
        }

        // The position includes all groups but excludes the row being replaced.
        public List<PhraseItem> Peers(string code, PhraseItem except)
        {
            return Items.Where(x => x != except && x.Code == code).OrderBy(x => x.Position).ToList();
        }

        public int DefaultPosition(string code, PhraseItem except)
        {
            var peers = Peers(code, except);
            return peers.Count == 0 ? 1 : peers[peers.Count - 1].Position + 1;
        }

        public int MaxPositionFor(string code, PhraseItem except)
        {
            int limit = Math.Max(MaxPosition, DefaultPosition(code, except));
            return except != null && except.Position > limit ? except.Position : limit;
        }

        public PhraseItem Put(PhraseItem item, string code, string text, string group, int position)
        {
            if (Issue != null) throw new InvalidDataException(Issue);
            if (!DataStore.ValidPhrase(code, text))
                throw new InvalidDataException("请填写编码和内容，编码不能含空格，内容不能以 # 开头，均不能含控制字符。");
            if (item != null && !Items.Contains(item)) throw new InvalidDataException("请重新选择词条。");
            var peers = Peers(code, item);
            var duplicate = peers.FirstOrDefault(x => x.Text == text);
            if (duplicate != null)
                throw new InvalidDataException("相同词条已在「" + duplicate.Group + "」第 " + duplicate.Position + " 位。");
            int max = Math.Max(MaxPosition, peers.Count == 0 ? 1 : peers[peers.Count - 1].Position + 1);
            if (item != null && item.Position > max) max = item.Position;
            if (position < 1 || position > max)
                throw new InvalidDataException("候选位置范围为 1 至 " + max + "。");

            bool isNew = item == null;
            bool sameCode = !isNew && item.Code == code;
            int oldPos = isNew ? 0 : item.Position;
            if (isNew)
            {
                item = new PhraseItem();
                Items.Add(item);
            }
            else if (!sameCode)
            {
                CompactAfterRemoval(Peers(item.Code, item), oldPos);
            }

            bool reorder = !sameCode || oldPos != position;
            item.Code = code;
            item.Text = text;
            item.Group = group ?? DefaultGroup(code, text);
            if (reorder)
            {
                bool occupied = peers.Any(x => x.Position == position);
                if (sameCode && occupied && position > oldPos)
                    ShiftCollisionsUp(peers, position);
                else if (occupied)
                    ShiftCollisions(peers, position);
                item.Position = position;
                peers.Add(item);
                AssignWeights(peers);
            }
            return item;
        }

        public void Remove(PhraseItem item)
        {
            if (Items.Remove(item)) CompactAfterRemoval(Peers(item.Code, null), item.Position);
        }

        public int Merge(PhraseBook incoming, HashSet<string> selected, string destination, bool prepend)
        {
            if (incoming.Issue != null) throw new InvalidDataException(incoming.Issue);
            var seen = new HashSet<string>(Items.Select(x => Key(x.Code, x.Text)));
            var added = incoming.Items.Where(x => selected.Contains(x.Group))
                .GroupBy(x => x.Code).SelectMany(g => g.OrderBy(x => x.Position))
                .Where(x => seen.Add(Key(x.Code, x.Text)))
                .Select(x => new PhraseItem { Code = x.Code, Text = x.Text, Position = x.Position, Group = ResolveGroup(destination ?? x.Group) }).ToList();
            if (added.Count == 0) return 0;
            var existing = Items.ToLookup(x => x.Code);
            foreach (var group in added.GroupBy(x => x.Code))
            {
                var incomingList = group.ToList();
                var prior = existing[group.Key].OrderBy(x => x.Position).ToList();
                if (prior.Count == 0)
                {
                    // Preserve incoming explicit candidate positions when the code is brand new locally.
                    AssignWeights(incomingList);
                    continue;
                }
                if (prepend)
                {
                    for (int i = 0; i < incomingList.Count; i++) incomingList[i].Position = i + 1;
                    int slot = incomingList.Count + 1;
                    foreach (var p in prior)
                    {
                        if (p.Position < slot)
                        {
                            p.Position = slot;
                            slot++;
                        }
                        else break;
                    }
                }
                else
                {
                    int start = prior[prior.Count - 1].Position + 1;
                    for (int i = 0; i < incomingList.Count; i++) incomingList[i].Position = start + i;
                }
                prior.AddRange(incomingList);
                AssignWeights(prior);
            }
            Items.AddRange(added);
            return added.Count;
        }
    }
}
