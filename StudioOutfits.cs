using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using static StudioUI;

public partial class Studio
{
    private bool manual;

    private void ToggleManual()
    {
        if (loading) return;
        if (!manual)
        {
            manual=true;
            Refresh();
            return;
        }
        manual=false;
        if (worn!=null) _=SelectPiece(anchor??worn.Top);
        else Refresh();
    }

    private async Task ReplacePiece(Piece piece)
    {
        if (loading || !piece.Roles.Contains(role)) return;
        var items=catalog.For(role).ToArray();
        var look=worn??Catalog.Recommend(piece.Set>0 || piece.Slot is "top" or "bottom" ? piece :
            items.First(p=>p.Slot=="top"),items).FirstOrDefault();
        if (look==null) return;
        if(piece.Position=="outer" && look.Top.Set==0)
        {
            var inner=items.First(p=>p.Set==piece.Set && p.Position=="top");
            look=look with { Top=inner };
        }
        var edited=look.Change(piece.Position,piece);
        await Switch(edited with { Scene="自选" });
    }

    private void ManualSummary()
    {
        if(worn==null)
        {
            Surface(choices,0,65,534,198,Soft,18);
            LabelAt(choices,"先选一件单品，再点击其他单品逐件替换",0,135,534,50,17,Accent,false,HorizontalAlignment.Center);
            return;
        }
        var current=worn.Display.ToArray();
        if(current.Length>4 || current.Any(p=>p.Set>0))
        {
            for(int i=0;i<current.Length;i++)
            {
                var part=current[i];
                int x=270*(i%2),y=62+43*(i/2);
                var card=ActionAt(choices,"",x,y,264,39,()=>{category=part.Slot;Refresh();},Soft);
                photos.Show(card,role,part,5,3,33,33);
                LabelAt(card,part.Name,43,2,171,35,14,Ink);
                if(part.Slot=="extra" || part.Position=="outer")
                    ActionAt(choices,"移除",x+211,y+2,50,35,()=>{
                        if(!loading && worn!=null) _=Switch(worn.Change(part.Position,null) with { Scene="自选" });
                    },Soft,Accent,14,13);
            }
            return;
        }
        for(int i=0;i<4;i++)
        {
            string slot=categories[i];
            var piece=worn.Pieces.FirstOrDefault(p=>p.Slot==slot);
            int x=i%2*273,y=64+i/2*85;
            var card=ActionAt(choices,"",x,y,261,76,()=>{ category=slot; Refresh(); },Soft);
            if(piece!=null) photos.Show(card,role,piece,9,6,63,64);
            LabelAt(card,tabs[i],79,9,120,24,14,Muted);
            LabelAt(card,piece?.Name??"选择配饰",79,32,174,32,15,Ink,true);
            if(slot=="extra" && piece!=null)
                ActionAt(choices,"移除",x+194,y+5,60,29,()=>{
                    if(!loading && worn!=null) _=Switch(worn.Change(piece.Position,null) with { Scene="自选" });
                },Soft,Accent,14,14);
        }
        LabelAt(choices,"点击衣橱中的单品替换同类衣物，其余搭配保持不变",0,232,534,42,15,Muted);
    }

    private static LineEdit NameInput(Control parent,float x,float y,float w,string initial)
    {
        var input=Place(parent,new LineEdit { MaxLength=16,Text=initial,PlaceholderText="请输入名称",ClearButtonEnabled=true },x,y,w,42);
        input.AddThemeStyleboxOverride("normal",Box(Soft,10,1,Line));
        input.AddThemeStyleboxOverride("focus",Box(Colors.Transparent,10,1,Accent));
        input.AddThemeColorOverride("font_color",Ink);
        input.AddThemeColorOverride("font_placeholder_color",Muted);
        input.AddThemeColorOverride("caret_color",Accent);
        return input;
    }

    private void SaveLookDialog()
    {
        if(!closetReady) { message.Text="本地套装读取失败，已暂停写入"; return; }
        if(loading || worn==null || modal!=null) return;
        var outfit=worn;
        var box=Dialog("保存套装");
        int i=0;
        int w=424/Math.Max(4,outfit.Pieces.Count());
        foreach(var piece in outfit.Display) photos.Show(box,role,piece,35+w*i++,78,w-4,91);
        var input=NameInput(box,32,191,428,outfit.Scene+"搭配 "+(closet.Outfits.Count(s=>s.Role==role)+1));
        var status=LabelAt(box,"",32,238,428,32,14,Accent);
        ActionAt(box,"保存",32,279,428,48,()=>{
            if(!PersonalCloset.ValidName(input.Text.Trim())) { status.Text="请填写套装名称"; return; }
            try
            {
                closet.SaveOutfit(role,input.Text.Trim(),outfit);
                CloseDialog();
                message.Text="套装已保存到「我的套装」";
            }
            catch(Exception) { status.Text="保存失败，请检查本机存储空间和目录权限"; }
        },Accent,Paper);
        input.GrabFocus();
        input.SelectAll();
    }

    private void MyOutfits()
    {
        if(!closetReady) { message.Text="本地套装读取失败，请检查本机文件"; return; }
        if(loading || modal!=null) return;
        var box=Dialog("我的套装");
        var saved=closet.Outfits.Where(s=>s.Role==role).ToArray();
        if(saved.Length==0)
        {
            LabelAt(box,"试穿喜欢的搭配后，点击「保存套装」",20,150,452,48,17,Muted,false,HorizontalAlignment.Center);
            return;
        }
        var scroll=Place(box,new ScrollContainer { HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled },24,76,454,258);
        var rows=Put(scroll,new Control { CustomMinimumSize=new Vector2(430,saved.Length*85) });
        for(int i=0;i<saved.Length;i++)
        {
            var entry=saved[i];
            var look=entry.Resolve(catalog);
            var row=ActionAt(rows,"",0,i*85,364,78,async ()=>{
                if(look==null || loading) return;
                CloseDialog();
                await Switch(look);
                if(worn!=look || loading) return;
                anchor=null;
                looks.Clear();
                manual=true;
                Refresh();
            },Soft);
            LabelAt(row,entry.Name,14,4,270,29,16,Ink,true);
            int j=0;
            if(look!=null)
            {
                int w=Math.Min(51,275/look.Pieces.Count());
                foreach(var p in look.Display) photos.Show(row,role,p,14+w*j++,34,w-3,39);
            }
            else LabelAt(row,"部分单品不可用",14,35,236,32,14,Muted);
            LabelAt(row,look==null?"":"试穿",294,20,62,38,16,Accent,true);
            ActionAt(rows,"删除",369,i*85+18,60,42,()=>{
                CloseDialog();
                var confirm=Dialog("删除套装");
                LabelAt(confirm,"确定删除「"+entry.Name+"」？",32,105,430,42,17,Ink);
                var hint=LabelAt(confirm,"衣橱中的单品会保留。",32,152,430,48,15,Muted);
                ActionAt(confirm,"取消",32,275,200,48,()=>{CloseDialog(); MyOutfits();},Soft);
                ActionAt(confirm,"删除",248,275,210,48,()=>{
                    try { closet.RemoveOutfit(entry); CloseDialog(); MyOutfits(); }
                    catch(Exception) { hint.Text="删除失败，请检查目录权限"; }
                },Accent,Paper);
            },Paper,Muted,12,14);
        }
    }
}
