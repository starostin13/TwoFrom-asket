#nullable enable
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using HtmlAgilityPack;

namespace ArmyGeneratorMaui
{
    internal record MunitorumFactionLink(string Name, string Url);

    // Parses pages of the Munitorum Field Manual (mfm.warhammer-community.com) into the faction JSON format.
    internal static class MunitorumParser
    {
        private static readonly Regex ResolveScript = new(@"\$RS\(""(S:[^""]+)"",""(P:[^""]+)""\)", RegexOptions.Compiled);
        private static readonly Regex Points = new(@"(\d+)\s*pts", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex ModelCount = new(@"^(\d+)\s+models?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex SubsequentCosts = new(@"^YOUR\s+2ND\s*\+\s+UNIT\s+COSTS", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly HashSet<string> SmallWords = new(StringComparer.OrdinalIgnoreCase) { "of", "the", "in", "and", "on", "to", "a" };

        internal static List<MunitorumFactionLink> ParseFactionLinks(string html, Uri baseUri)
        {
            var doc = Load(html);
            var links = new List<MunitorumFactionLink>();
            var anchors = doc.DocumentNode.SelectNodes("//main//a[@href][.//div]");
            if (anchors == null)
                return links;

            foreach (var anchor in anchors)
            {
                var nameNode = anchor.SelectSingleNode(".//div[contains(concat(' ', normalize-space(@class), ' '), ' text-xl ')]");
                var name = Text(nameNode);
                if (name.Length == 0)
                    continue;
                var url = new Uri(baseUri, WebUtility.HtmlDecode(anchor.GetAttributeValue("href", ""))).ToString();
                if (links.All(l => l.Url != url))
                    links.Add(new MunitorumFactionLink(name, url));
            }
            return links;
        }

        internal static string ParseFactionJson(string html)
        {
            var doc = Load(html);
            ResolveStreamedChunks(doc);

            var units = ParseUnits(doc);
            if (units.Count == 0)
                throw new InvalidDataException("No units found on the faction page.");

            return JsonSerializer.Serialize(
                new Dictionary<string, object> { ["Units"] = units, ["Detachments"] = ParseDetachments(doc) },
                new JsonSerializerOptions { WriteIndented = true });
        }

        private static HtmlDocument Load(string html)
        {
            var doc = new HtmlDocument();
            doc.LoadHtml(html);
            return doc;
        }

        // The page streams suspense chunks: content arrives in hidden "S:x" divs and a script
        // moves it in place of the "P:x" template. Repeat that step here, in document order.
        private static void ResolveStreamedChunks(HtmlDocument doc)
        {
            var byId = new Dictionary<string, HtmlNode>();
            foreach (var node in doc.DocumentNode.Descendants())
            {
                var id = node.GetAttributeValue("id", "");
                if (id.StartsWith("S:") || id.StartsWith("P:"))
                    byId[id] = node;
            }

            var scripts = doc.DocumentNode.Descendants("script").ToList();
            foreach (var script in scripts)
            {
                foreach (Match match in ResolveScript.Matches(script.InnerText))
                {
                    if (!byId.TryGetValue(match.Groups[1].Value, out var chunk) ||
                        !byId.TryGetValue(match.Groups[2].Value, out var placeholder) ||
                        placeholder.ParentNode == null)
                        continue;

                    var parent = placeholder.ParentNode;
                    foreach (var child in chunk.ChildNodes.ToList())
                        parent.InsertBefore(child, placeholder);
                    placeholder.Remove();
                    chunk.Remove();
                }
            }
        }

        private static List<Dictionary<string, object>> ParseUnits(HtmlDocument doc)
        {
            var section = SectionAfterHeading(doc, "UNITS");
            var result = new List<Dictionary<string, object>>();
            if (section == null)
                return result;

            var parsed = new List<(string Name, List<(int Models, int Cost)> Costs, List<(int Models, int Cost)> SubsequentCosts, List<string> Lead, List<Dictionary<string, object>> Weapons)>();
            foreach (var block in section.Descendants("div"))
            {
                var children = block.ChildNodes.Where(n => n.Name == "div").ToList();
                if (children.Count < 2 || !IsCostBlock(children[1]))
                    continue;

                var name = Text(children[0]).Trim(['▼', '▲', ' ']);
                var costs = new List<(int, int)>();
                var subsequentCosts = new List<(int, int)>();
                var lead = new List<string>();
                var weapons = new List<Dictionary<string, object>>();
                var firstCostsTaken = false;
                foreach (var child in children.Skip(1))
                {
                    var header = Text(child.SelectSingleNode("./div"));
                    if (header.StartsWith("YOUR", StringComparison.OrdinalIgnoreCase))
                    {
                        var isSubsequent = SubsequentCosts.IsMatch(header);
                        if (!isSubsequent && firstCostsTaken)
                            continue;
                        if (!isSubsequent)
                            firstCostsTaken = true;
                        var target = isSubsequent ? subsequentCosts : costs;
                        foreach (var li in child.Descendants("li"))
                        {
                            var spans = li.Descendants("span").ToList();
                            if (spans.Count < 2)
                                continue;
                            var points = Points.Match(Text(spans[^1]));
                            if (!points.Success)
                                continue;
                            var count = ModelCount.Match(Text(spans[0]));
                            target.Add((count.Success ? int.Parse(count.Groups[1].Value) : 1, int.Parse(points.Groups[1].Value)));
                        }
                    }
                    else if (header.StartsWith("WARGEAR", StringComparison.OrdinalIgnoreCase))
                    {
                        foreach (var li in child.Descendants("li"))
                        {
                            var spans = li.Descendants("span").ToList();
                            if (spans.Count == 0)
                                continue;
                            var weaponName = Regex.Replace(Text(spans[0]), @"^per\s+", "", RegexOptions.IgnoreCase);
                            var weaponCost = spans.Count > 1 ? Points.Match(Text(spans[^1])) : Match.Empty;
                            if (weaponName.Length == 0)
                                continue;
                            weapons.Add(new Dictionary<string, object>
                            {
                                ["Name"] = weaponName,
                                ["Cost"] = weaponCost.Success ? int.Parse(weaponCost.Groups[1].Value) : 0,
                                ["MinCount"] = 0,
                                ["MaxCount"] = -1
                            });
                        }
                    }
                    else if (header.StartsWith("LEADER", StringComparison.OrdinalIgnoreCase))
                    {
                        var list = Text(child.Descendants("span").LastOrDefault());
                        lead.AddRange(list.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
                    }
                }

                if (name.Length > 0 && costs.Count > 0)
                    parsed.Add((name, costs, subsequentCosts, lead, weapons));
            }

            var canonical = parsed
                .GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => TitleCase(g.Key), StringComparer.OrdinalIgnoreCase);

            foreach (var unit in parsed.GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Select(g => g.First()))
            {
                var costs = unit.Costs.OrderBy(c => c.Models).ToList();
                var entry = new Dictionary<string, object>
                {
                    ["Name"] = canonical[unit.Name]
                };
                if (costs.Count > 1)
                {
                    entry["ModelCosts"] = costs.ToDictionary(c => c.Models.ToString(CultureInfo.InvariantCulture), c => c.Cost);
                }
                else
                {
                    entry["MinModels"] = 1;
                    entry["MaxModels"] = 1;
                }
                if (unit.SubsequentCosts.Count > 0)
                {
                    // Fixed-size units are represented as one model regardless of their actual size.
                    entry["SubsequentModelCosts"] = unit.SubsequentCosts.ToDictionary(
                        c => (costs.Count == 1 && c.Models == costs[0].Models ? 1 : c.Models).ToString(CultureInfo.InvariantCulture),
                        c => c.Cost);
                }
                entry["Experience"] = new[]
                {
                    new Dictionary<string, object> { ["Level"] = "Regular", ["BaseCost"] = costs[0].Cost, ["AdditionalModelCost"] = 0 }
                };
                entry["Weapons"] = unit.Weapons;
                entry["DetachUpgrade"] = unit.Lead.Count > 0;
                if (unit.Lead.Count > 0)
                    entry["Lead"] = unit.Lead.Select(l => canonical.TryGetValue(l, out var c) ? c : TitleCase(l)).ToList();
                result.Add(entry);
            }
            return result;
        }

        private static bool IsCostBlock(HtmlNode node)
            => Text(node.SelectSingleNode("./div")).StartsWith("YOUR", StringComparison.OrdinalIgnoreCase)
               && node.SelectSingleNode("./ul") != null;

        private static List<Dictionary<string, object>> ParseDetachments(HtmlDocument doc)
        {
            var result = new List<Dictionary<string, object>>();
            var section = SectionAfterHeading(doc, "DETACHMENTS");
            if (section == null)
                return result;

            foreach (var block in section.Descendants("div"))
            {
                var title = block.SelectSingleNode("./div[span][1]");
                var enhancements = block.SelectNodes("./div[div[1][normalize-space(.)='ENHANCEMENTS']]/ul/li");
                if (title == null || block.ParentNode == null)
                    continue;

                var spans = title.Elements("span").ToList();
                var dp = Regex.Match(Text(spans.Last()), @"(\d+)\s*DP", RegexOptions.IgnoreCase);
                if (enhancements == null && !dp.Success)
                    continue;
                var upgrades = new List<Dictionary<string, object>>();
                foreach (var li in enhancements ?? Enumerable.Empty<HtmlNode>())
                {
                    var itemSpans = li.Descendants("span").ToList();
                    if (itemSpans.Count < 2)
                        continue;
                    var cost = Points.Match(Text(itemSpans[^1]));
                    if (!cost.Success)
                        continue;
                    upgrades.Add(new Dictionary<string, object>
                    {
                        ["Name"] = Text(itemSpans[0]),
                        ["Cost"] = int.Parse(cost.Groups[1].Value),
                        ["Unique"] = true,
                        ["MaxCount"] = 1
                    });
                }

                var detachment = new Dictionary<string, object> { ["Name"] = TitleCase(Text(spans[0])) };
                if (dp.Success)
                    detachment["DP"] = int.Parse(dp.Groups[1].Value);
                detachment["MaxDetachUpgrades"] = 1;
                detachment["Upgrades"] = upgrades;
                result.Add(detachment);
            }
            return result;
        }

        private static HtmlNode? SectionAfterHeading(HtmlDocument doc, string heading)
        {
            var h3 = doc.DocumentNode.Descendants("h3")
                .FirstOrDefault(h => string.Equals(Text(h), heading, StringComparison.OrdinalIgnoreCase));
            return h3?.ParentNode;
        }

        private static string Text(HtmlNode? node)
            => node == null
                ? string.Empty
                : Regex.Replace(WebUtility.HtmlDecode(node.InnerText).Replace('\u2019', '\'').Replace('\u2018', '\''), @"\s+", " ").Trim();

        internal static string TitleCase(string value)
        {
            if (value != value.ToUpperInvariant())
                return value;

            var words = value.ToLowerInvariant().Split(' ');
            for (var i = 0; i < words.Length; i++)
            {
                if (i > 0 && SmallWords.Contains(words[i]))
                    continue;
                words[i] = CapitalizeParts(words[i], '-');
            }
            return string.Join(' ', words);
        }

        private static string CapitalizeParts(string word, char separator)
            => string.Join(separator, word.Split(separator).Select(p => p.Length == 0 ? p : char.ToUpperInvariant(p[0]) + p[1..]));
    }
}
