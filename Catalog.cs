using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.RegularExpressions;

public record Piece(string Id, string Name, string Slot, string Color, string[] Scenes,
                    string Tone, string Model, string[] Roles,string? Part=null,int Set=0,string? Art=null)
{
    public string Position=>Part??(Model switch {
        "chain"=>"neck", "watch" or "m_watch" or "m_band"=>"wrist",
        "bag" or "m_workbag"=>"bag", _=>Slot
    });
}

public record Look(string Scene, Piece Top, Piece Bottom, Piece Shoes,
    Piece? Outer=null, Piece? Socks=null, Piece? Hat=null, Piece? Neck=null,
    Piece? Chest=null, Piece? Bag=null, Piece? Wrist=null)
{
    // Keep the first three render slots stable for the fitting pass and old saves.
    public IEnumerable<Piece> Pieces => new[] { Top, Bottom, Shoes, Outer, Socks, Hat, Neck, Chest, Bag, Wrist }.OfType<Piece>();
    public IEnumerable<Piece> Display => new[] { Outer, Top, Bottom, Shoes, Socks, Hat, Neck, Chest, Bag, Wrist }.OfType<Piece>();
    public Piece? Extra=>Pieces.FirstOrDefault(p=>p.Slot=="extra");

    public Look Change(string position, Piece? p)=>position switch {
        "top" when p!=null => this with { Top=p,Outer=p.Set==0?null:Outer },
        "bottom" when p!=null => this with { Bottom=p },
        "shoes" when p!=null => this with { Shoes=p },
        "outer" => this with { Outer=p }, "socks"=>this with { Socks=p },
        "hat"=>this with { Hat=p }, "neck"=>this with { Neck=p },
        "chest"=>this with { Chest=p }, "bag"=>this with { Bag=p },
        "wrist"=>this with { Wrist=p }, _=>throw new InvalidDataException("无效的单品位置")
    };

    public static Look? Assemble(string scene,IEnumerable<Piece> pieces)
    {
        var all=pieces.ToArray();
        if(all.Select(p=>p.Position).Distinct().Count()!=all.Length) return null;
        Piece? Find(string part)=>all.FirstOrDefault(p=>p.Position==part);
        if(Find("top") is not Piece top || Find("bottom") is not Piece bottom ||
           Find("shoes") is not Piece shoes || (Find("outer")!=null && top.Set==0)) return null;
        return new Look(scene,top,bottom,shoes,Find("outer"),Find("socks"),Find("hat"),
            Find("neck"),Find("chest"),Find("bag"),Find("wrist"));
    }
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
                (p.Art!=null && !Regex.IsMatch(p.Art,@"^[0-9]{2}_[a-z]+\.png\z")) ||
                (p.Set>0 && (p.Art==null || p.Position is not ("outer" or "top" or "bottom" or "shoes" or "socks" or "hat" or "neck" or "wrist" or "chest" or "bag"))) ||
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
        if (!available.Contains(anchor)) return [];
        if(anchor.Set>0)
        {
            var original=Look.Assemble("原图",available.Where(p=>p.Set==anchor.Set && p.Roles.Intersect(anchor.Roles).Any()));
            return original==null?[]:[original];
        }
        if (anchor.Slot is not ("top" or "bottom")) return [];
        string other = anchor.Slot == "top" ? "bottom" : "top";
        var candidates = new List<(Look Look, Piece Match, int Score)>();
        foreach (var scene in anchor.Scenes)
        {
            var options = available.Where(p => p.Set==0 && p.Scenes.Contains(scene) &&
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
                var look=new Look(scene,top,bottom,shoes);
                candidates.Add((extra==null?look:look.Change(extra.Position,extra), match, score));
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
