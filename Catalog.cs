using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.RegularExpressions;

public record Piece(string Id, string Name, string Slot, string Color, string[] Scenes,
                    string Tone, string Model, string[] Roles);

public record Look(string Scene, Piece Top, Piece Bottom, Piece Shoes, Piece? Extra)
{
    public IEnumerable<Piece> Pieces => new[] { Top, Bottom, Shoes, Extra }.OfType<Piece>();
}

public record Catalog(int Version, string[] Roles, Piece[] Items)
{
    public static Catalog Parse(string json)
    {
        var catalog = JsonSerializer.Deserialize<Catalog>(json, JsonSerializerOptions.Web)
            ?? throw new InvalidDataException("衣橱文件为空");
        if (catalog.Version != 1 || catalog.Items is not { Length: > 0 } || catalog.Roles==null ||
            !catalog.Roles.SequenceEqual(new[] { "female", "male" }))
            throw new InvalidDataException("衣橱版本或角色不兼容");
        var ids = new HashSet<string>();
        foreach (var p in catalog.Items)
        {
            if (p == null || string.IsNullOrEmpty(p.Id) || !ids.Add(p.Id) ||
                !Regex.IsMatch(p.Id, @"^[a-z0-9_]+\z") ||
                !Regex.IsMatch(p.Model??"", @"^[a-z0-9_]+\z") ||
                !Regex.IsMatch(p.Color??"", @"^[a-f0-9]{6}\z") ||
                p.Slot is not ("top" or "bottom" or "shoes" or "extra") ||
                p.Roles is not { Length: > 0 } || p.Roles.Except(catalog.Roles).Any() ||
                p.Scenes is not { Length: > 0 } || p.Scenes.Any(string.IsNullOrWhiteSpace) ||
                string.IsNullOrWhiteSpace(p.Tone) || string.IsNullOrWhiteSpace(p.Name))
                throw new InvalidDataException("单品数据错误");
        }
        return catalog;
    }

    public IEnumerable<Piece> For(string role) => Items.Where(p => p.Roles.Contains(role));

    // Keep one result per complementary garment and favor different scenes.
    public static List<Look> Recommend(Piece anchor, IReadOnlyCollection<Piece> available)
    {
        if (!available.Contains(anchor) || anchor.Slot is not ("top" or "bottom")) return [];
        string other = anchor.Slot == "top" ? "bottom" : "top";
        var candidates = new List<(Look Look, Piece Match, int Score)>();
        foreach (var scene in anchor.Scenes)
        {
            var options = available.Where(p => p.Scenes.Contains(scene) &&
                p.Roles.Intersect(anchor.Roles).Any()).ToArray();
            foreach (var match in options.Where(p => p.Slot == other))
            {
                Piece top = other == "top" ? match : anchor;
                Piece bottom = other == "bottom" ? match : anchor;
                var shoes = options.Where(p => p.Slot == "shoes")
                    .OrderByDescending(p => p.Scenes[0] == scene)
                    .ThenByDescending(p => p.Tone == bottom.Tone).FirstOrDefault();
                if (shoes == null) continue;
                var extra = options.Where(p => p.Slot == "extra")
                    .OrderByDescending(p => p.Scenes[0] == scene).FirstOrDefault();
                int score = (match.Scenes[0] == scene ? 3 : 0) +
                    (match.Tone != anchor.Tone ? 2 : 0) + (anchor.Scenes[0] == scene ? 1 : 0);
                candidates.Add((new Look(scene, top, bottom, shoes, extra), match, score));
            }
        }
        var result = new List<Look>();
        while (candidates.Count > 0 && result.Count < 3)
        {
            var best = candidates.OrderBy(c => result.Any(r => r.Scene == c.Look.Scene))
                .ThenByDescending(c => c.Score).ThenBy(c => c.Match.Id, StringComparer.Ordinal).First();
            result.Add(best.Look);
            candidates.RemoveAll(c => c.Match.Id == best.Match.Id);
        }
        return result;
    }
}
