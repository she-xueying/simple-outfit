using System;
using System.IO;
using System.Text.Json;
using System.Linq;
using System.Collections.Generic;

internal sealed record SavedOutfit(string Name,string Role,string Scene,string[] Ids)
{
    public Look? Resolve(Catalog catalog)
    {
        if(Ids is not { Length: 3 or 4 } || !PersonalCloset.ValidName(Name) ||
           !PersonalCloset.ValidName(Scene) || !catalog.Roles.Contains(Role)) return null;
        var parts=Ids.Select(id=>catalog.For(Role).FirstOrDefault(p=>p.Id==id)).ToArray();
        if(parts[0]?.Slot!="top" || parts[1]?.Slot!="bottom" || parts[2]?.Slot!="shoes" ||
           (parts.Length==4 && parts[3]?.Slot!="extra")) return null;
        return new Look(Scene,parts[0]!,parts[1]!,parts[2]!,parts.ElementAtOrDefault(3));
    }
}

internal sealed class PersonalCloset(string directory)
{
    private readonly string path=Path.Combine(directory,"outfits-v1.json");
    public List<SavedOutfit> Outfits { get; private set; }=[];
    public static bool ValidName(string? value)=>!string.IsNullOrWhiteSpace(value) &&
        value.Length<=32 && !value.Any(char.IsControl);

    public void Load()
    {
        if(!File.Exists(path)) return;
        if(new FileInfo(path).Length>4*1024*1024) throw new InvalidDataException();
        var entries=JsonSerializer.Deserialize<List<SavedOutfit>>(File.ReadAllBytes(path));
        if(entries==null || entries.Any(s=>s==null || !ValidName(s.Name) || !ValidName(s.Scene)
            || s.Role is not ("male" or "female") || s.Ids is not { Length: 3 or 4 }))
            throw new InvalidDataException();
        Outfits=entries;
    }

    private static void Write(string destination,byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        string temp=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllBytes(temp,bytes);
            File.Move(temp,destination,true);
        }
        finally { File.Delete(temp); }
    }

    private void Commit(List<SavedOutfit> next)
    {
        var bytes=JsonSerializer.SerializeToUtf8Bytes(next);
        if(bytes.Length>4*1024*1024) throw new InvalidDataException();
        Write(path,bytes);
        Outfits=next;
    }

    public void SaveOutfit(string role,string name,Look look)
    {
        if(!ValidName(name) || look.Pieces.Any(p=>!p.Roles.Contains(role))) throw new InvalidDataException();
        Commit([new SavedOutfit(name,role,look.Scene,look.Pieces.Select(p=>p.Id).ToArray()),..Outfits]);
    }

    public void RemoveOutfit(SavedOutfit entry)=>Commit(Outfits.Where(s=>s!=entry).ToList());
}
