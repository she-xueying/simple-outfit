using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static StudioUI;

public partial class Studio : Control
{
    private readonly DressingRoom room = new();
    private readonly Control stage = new(), wardrobe = new(), choices = new(), roles = new();
    private readonly Label message = new();
    private readonly string[] categories = ["top", "bottom", "shoes", "extra"];
    private readonly string[] tabs = ["上衣", "下装", "鞋子", "配饰"];
    private Thumbnails photos = null!;
    private Catalog catalog = null!;
    private PersonalCloset closet = null!;
    private bool closetReady;
    private StudioData settings = new();
    private string role = "female";
    private string category = "top";
    private int request;
    private Look? worn;
    private Piece? anchor;
    private List<Look> looks = [];
    private bool cleared;
    private bool loading;
    private Panel? modal;
    private Control backdrop = null!;
    private Control tools = null!;
    private TextureRect shadow=null!;
    private readonly List<Button> directions=[];

    public override async void _Ready()
    {
        Theme = new Theme { DefaultFont = new SystemFont {
            FontNames = ["Microsoft YaHei UI", "Microsoft YaHei", "Noto Sans CJK SC"]
        }};
        Engine.MaxFps = 60;
        OS.LowProcessorUsageMode = true;
        GetWindow().MinSize = new Vector2I(920,620);
        settings = StudioData.Read(out bool recovered);
        var desktop = DisplayServer.ScreenGetUsableRect().Size;
        if (desktop.X > 0 && desktop.Y > 0)
        {
            GetWindow().Size = new Vector2I(Math.Min(settings.Width,desktop.X-42),
                Math.Min(settings.Height,desktop.Y-64));
            GetWindow().MoveToCenter();
        }
        StudioData.Log("");
        try { catalog = Catalog.Parse(FileAccess.GetFileAsString("res://data/catalog.json")); }
        catch (Exception)
        {
            StudioData.Log("CATALOG");
            LabelAt(this,"衣橱文件已损坏，请重新安装完整客户端。",60,50,780,60,22);
            return;
        }
        closet=new PersonalCloset(ProjectSettings.GlobalizePath("user://wardrobe"));
        #if DEBUG
        if(OS.GetCmdlineUserArgs().Contains("--check-studio"))
            closet=new PersonalCloset(System.IO.Path.Combine(OS.GetUserDataDir(),Guid.NewGuid().ToString("N")));
        #endif
        try { closet.Load(); closetReady=true; }
        catch(Exception) { closetReady=false; }
        backdrop = Put(this,new ColorRect { Color = new Color("fcf7f3") });
        Put(this,stage);
        shadow=Put(backdrop,new TextureRect { Texture=Glow(new Color("503a2b45")),
            ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter=MouseFilterEnum.Ignore });
        room.ViewChanged += LayoutViews;
        Put(stage,room);
        room.Quality(settings.Low);
        photos=Put(this,new Thumbnails { Room=room });
        Put(stage,roles);
        Put(this,wardrobe);
        Put(this,choices);
        tools=Put(stage,new Control());
        Put(stage,message);
        message.HorizontalAlignment=HorizontalAlignment.Center;
        message.AddThemeColorOverride("font_color",Accent);
        message.AddThemeFontSizeOverride("font_size",16);
        message.MouseFilter=MouseFilterEnum.Ignore;
        Resized += Layout;
        Layout();
        await Reset(role);
        if (recovered) message.Text = "设置已恢复";
        if (!closetReady) message.Text="本地套装读取失败，已暂停写入";
        #if DEBUG
        if (OS.GetCmdlineUserArgs().Contains("--check-studio")) await CheckStudio();
        #endif
    }

    private void LayoutViews()
    {
        shadow.Visible=room.ShowShadow;
        shadow.Size=new Vector2(4.7f,.66f)*room.Unit;
        shadow.Position=new Vector2(room.Size.X/2,room.Position.Y+room.Ground)-shadow.Size/2;
        for(int i=0;i<directions.Count;i++)
            directions[i].SetPressedNoSignal(room.FixedView==i);
    }

    private void Layout()
    {
        float left = Size.X-610;
        float height=Size.Y;
        backdrop.Size = Size;
        stage.Size = new Vector2(left,height);
        room.Position = new Vector2(0,125);
        room.Size = new Vector2(left,height-233);
        LayoutViews();
        roles.Position=new Vector2(32,29);
        roles.Size=new Vector2(200,48);
        const float barWidth=640;
        tools.Position=new Vector2((left-barWidth)/2,height-77);
        tools.Size=new Vector2(barWidth,54);
        message.Position=new Vector2(0,height-104);
        message.Size=new Vector2(left,24);
        wardrobe.Position=new Vector2(left,0);
        wardrobe.Size=new Vector2(610,height);
        choices.Position=new Vector2(left+38,height-303);
        choices.Size=new Vector2(534,284);
        directions.Clear();
        ClearChildren(tools);
        Surface(tools,0,0,barWidth,54,Paper,27);
        ActionAt(tools,"−",6,4,46,46,()=>room.Zoom(1/1.2f),Paper,Ink,23,24).TooltipText="缩小";
        ActionAt(tools,"＋",52,4,46,46,()=>room.Zoom(1.2f),Paper,Ink,23,21).TooltipText="放大";
        Surface(tools,104,15,1,24,Line);
        string[] titles=["正视图","侧视图","后视图"];
        for(int i=0;i<titles.Length;i++)
        {
            int index=i;
            var button=ActionAt(tools,titles[i],113+84*i,7,82,40,()=>room.SelectView(index),Paper,Ink,20);
            button.ToggleMode=true;
            button.ActionMode=BaseButton.ActionModeEnum.Press;
            button.AddThemeStyleboxOverride("pressed",Box(Accent,20));
            button.AddThemeStyleboxOverride("hover_pressed",Box(Accent,20));
            button.AddThemeColorOverride("font_pressed_color",Paper);
            button.AddThemeColorOverride("font_hover_pressed_color",Paper);
            directions.Add(button);
        }
        Surface(tools,372,15,1,24,Line);
        ActionAt(tools,"恢复视角",380,5,120,44,room.ResetView,Paper,Ink,22);
        Surface(tools,504,15,1,24,Line);
        ActionAt(tools,"重置试穿",510,5,122,44,()=>_ = Reset(role),Paper,Accent,22);
        LayoutViews();
        if (modal!=null) modal.Size=Size;
        Refresh();
    }

    private (string Role,string Category)? lastTab;
    private void Refresh()
    {
        ClearChildren(roles);
        Surface(roles,0,0,188,46,new Color("ffffffbc"),23);
        for (int i=0;i<2;i++)
        {
            string target=catalog.Roles[i];
            bool active=role==target;
            ActionAt(roles,i==0?"女模特":"男模特",4+i*90,4,90,38,()=>{
                if(target!=role || loading) _=Reset(target);
            },active?Accent:Colors.Transparent,active?Paper:Ink,20,15);
        }
        int offset=lastTab==(role,category)
            ? wardrobe.GetChildren().OfType<ScrollContainer>().FirstOrDefault()?.ScrollVertical??0 : 0;
        lastTab=(role,category);
        ClearChildren(wardrobe);
        Surface(wardrobe,0,0,610,Size.Y,Paper,0);
        LabelAt(wardrobe,"我的衣橱",38,29,229,49,30,Ink,true);
        ActionAt(wardrobe,"我的套装",391,34,102,37,MyOutfits,Soft,Accent,20,15);
        ActionAt(wardrobe,"设置",504,34,68,37,OpenSettings,Soft,Muted,20,15);
        Surface(wardrobe,38,140,534,1,Line,0);
        for(int i=0;i<4;i++)
        {
            string key=categories[i];
            bool active=category==key;
            ActionAt(wardrobe,tabs[i],38+i*134,91,132,46,()=>{
                category=key;
                Refresh();
            },Paper,active?Accent:Muted,8,17);
            if(active) Surface(wardrobe,38+i*134,138,132,3,Accent,2);
        }
        float cardHeight=(Size.Y-503)/2;
        var scroll=Place(wardrobe,new ScrollContainer {
            HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled
        },38,159,544,cardHeight*2+15);
        if(offset>0) scroll.SetDeferred(ScrollContainer.PropertyName.ScrollVertical,offset);
        var items = catalog.For(role).Where(p=>p.Slot==category).ToArray();
        var grid=Put(scroll,new Control { CustomMinimumSize=new Vector2(534,((items.Length+1)/2)*(cardHeight+14)-14) });
        for(int i=0;i<items.Length;i++)
        {
            var piece=items[i];
            bool selected=!manual && piece==anchor;
            bool wearing=worn?.Pieces.Contains(piece)==true;
            Color bg=selected?new Color("eaf0e8"):Soft;
            var card=ActionAt(grid,"",i%2*274,i/2*(cardHeight+14),260,cardHeight,()=>{
                if (manual) _=ReplacePiece(piece);
                else if (piece.Set>0 || piece.Slot is "top" or "bottom") _=SelectPiece(piece);
                else Details(piece);
            },bg);
            card.TooltipText=piece.Name+" · "+string.Join(" / ",piece.Scenes);
            if (selected) card.AddThemeStyleboxOverride("normal",Box(bg,14,2,Accent));
            photos.Show(card,role,piece,12,9,236,cardHeight-48);
            Surface(card,16,cardHeight-28,12,12,new Color(piece.Color),6);
            LabelAt(card,piece.Name,37,cardHeight-39,210,33,15,Ink);
            if (selected || wearing)
            {
                Surface(card,185,10,65,26,selected?Accent:Paper,14);
                LabelAt(card,selected?"已选":"试穿中",185,10,65,26,13,selected?Paper:Accent,false,HorizontalAlignment.Center);
            }
        }
        RefreshLooks();
    }

    private void RefreshLooks()
    {
        ClearChildren(choices);
        Surface(choices,0,0,534,1,Line,0);
        LabelAt(choices,manual?"手动搭配":"搭配推荐",0,14,110,40,22,Ink,true);
        ActionAt(choices,manual?"返回推荐":"手动搭配",326,15,99,37,ToggleManual,Soft,Accent,19,15);
        if(worn!=null) ActionAt(choices,"保存套装",435,15,99,37,SaveLookDialog,Accent,Paper,19,15);
        if(manual)
        {
            ManualSummary();
            return;
        }
        if(anchor!=null) LabelAt(choices,"已选   "+anchor.Name,115,14,200,40,15,Accent);
        if(looks.Count==0)
        {
            Surface(choices,0,65,534,198,new Color("f3f5ef"),18);
            var icon=Place(choices,new Control { MouseFilter=MouseFilterEnum.Ignore },240,103,56,48);
            icon.Draw+=()=>{
                icon.DrawArc(new Vector2(28,10),7,Mathf.Pi,Mathf.Pi*2.5f,30,Accent,2.4f,true);
                icon.DrawPolyline([new(28,17),new(28,21),new(3,35),new(3,38),new(53,38),new(53,35),new(28,21)],Accent,2.4f,true);
            };
            LabelAt(choices,anchor==null?"选择一件上衣或下装，试试整套搭配":"暂时找不到完整搭配，请换一件单品",0,164,534,38,17,Accent,false,HorizontalAlignment.Center);
            return;
        }
        for(int i=0;i<looks.Count;i++)
        {
            var look=looks[i];
            bool active=look==worn;
            float y=62+i*73;
            Color bg=active?new Color("e7efe6"):Soft;
            if(look.Outer!=null)
            {
                var set=ActionAt(choices,"",0,y,534,194,()=>_=Switch(look),bg);
                LabelAt(set,"原图搭配  ·  "+look.Pieces.Count()+" 件",16,6,356,34,16,Accent,true);
                LabelAt(set,active?"试穿中":"试穿",446,6,76,34,14,Accent,active,HorizontalAlignment.Center);
                int k=0;
                foreach(var p in look.Display)
                {
                    int x0=14+254*(k%2),y0=43+37*(k/2);
                    photos.Show(set,role,p,x0,y0,34,34);
                    LabelAt(set,p.Name,x0+42,y0,199,34,14,Ink);
                    k++;
                }
                continue;
            }
            var row=ActionAt(choices,"",0,y,534,64,()=>_=Switch(look),bg);
            row.TooltipText=string.Join(" · ",look.Pieces.Select(p=>p.Name));
            LabelAt(row,look.Scene,17,0,56,64,16,Accent,true);
            int j=0;
            foreach(var piece in look.Pieces)
            {
                photos.Show(row,role,piece,71+j%2*192,4+j/2*28,27,27);
                LabelAt(row,piece.Name,105+j%2*192,4+j/2*28,147,28,14,Ink);
                j++;
            }
            LabelAt(row,active?"试穿中":"试穿",451,0,76,64,14,Accent,active,HorizontalAlignment.Center);
        }
    }

    private int Begin()
    {
        room.Cancel();
        loading=true;
        message.Text="正在试穿…";
        return ++request;
    }

    private void Finish(string text="")
    {
        loading=false;
        message.Text=text;
        Refresh();
    }

    private async Task Reset(string target)
    {
        int current=Begin();
        bool loaded=await room.Wear(target,null);
        if(current!=request) return;
        if(!loaded)
        {
            StudioData.Log("BASE_LOAD");
            Finish("角色加载失败，请重试");
            return;
        }
        if(role!=target) category="top";
        manual=false;
        role=target;
        worn=null;
        anchor=null;
        looks.Clear();
        room.ResetView();
        Finish();
    }

    private async Task SelectPiece(Piece piece)
    {
        int current=Begin();
        var available=catalog.For(role).Where(p=>ResourceLoader.Exists(DressingRoom.PathFor(role,p.Model))).ToArray();
        var next=Catalog.Recommend(piece,available);
        foreach (var candidate in next.ToArray())
        {
            bool loaded=await room.Wear(role,candidate);
            if(current!=request) return;
            if(loaded)
            {
                anchor=piece;
                looks=next;
                worn=candidate;
                Finish();
                return;
            }
            StudioData.Log("OUTFIT_LOAD");
            next.Remove(candidate);
        }
        bool reset=await room.Wear(role,null);
        if(current!=request) return;
        if(reset)
        {
            worn=null;
            anchor=piece;
            looks.Clear();
        }
        Finish(reset?"":"加载失败，请重试");
    }

    private async Task Switch(Look look)
    {
        int current=Begin();
        bool loaded=await room.Wear(role,look);
        if(current!=request) return;
        if(loaded) worn=look;
        else StudioData.Log("OUTFIT_LOAD");
        Finish(loaded?"":"试穿失败，请重新选择搭配");
    }

    private Panel Dialog(string title)
    {
        modal=Surface(this,0,0,Size.X,Size.Y,new Color("18271e66"),0);
        modal.MouseFilter=MouseFilterEnum.Stop;
        var body=Surface(modal,0,0,492,360,Paper,20);
        body.SetAnchorsAndOffsetsPreset(LayoutPreset.Center,LayoutPresetMode.KeepSize);
        LabelAt(body,title,32,24,365,44,23,Ink,true);
        ActionAt(body,"×",419,23,43,43,CloseDialog,Soft,Ink,22,24);
        return body;
    }

    private void CloseDialog()
    {
        modal?.QueueFree();
        modal=null;
    }

    private void Details(Piece item)
    {
        var body=Dialog(item.Name);
        photos.Show(body,role,item,101,75,290,181);
        LabelAt(body,string.Join("  ·  ",item.Scenes),0,270,492,32,17,Accent,false,HorizontalAlignment.Center);
        LabelAt(body,"选择上衣或下装后，可在整套推荐中试穿",0,303,492,32,14,Muted,false,HorizontalAlignment.Center);
    }

    private void OpenSettings()
    {
        var body=Dialog("设置");
        LabelAt(body,"画面质量",32,91,145,40,17,Ink,true);
        ActionAt(body,settings.Low?"低   ·   切换为标准":"标准   ·   切换为低",264,90,192,39,()=>{
            settings=settings with { Low=!settings.Low };
            cleared=false;
            room.Quality(settings.Low);
            Save();
            CloseDialog();
            OpenSettings();
        },Soft,Accent);
        LabelAt(body,"试穿记录仅在本次使用中保留。诊断文件由你手动导出。",32,151,440,32,15,Muted);
        ActionAt(body,"导出诊断",32,201,198,45,ExportLog,Soft);
        ActionAt(body,"清除本地数据",245,201,211,45,()=>{
            var prompt=Put(this,new ConfirmationDialog { Title="清除本地数据",DialogText="将删除本地设置、备份和诊断日志，并恢复默认画质。",OkButtonText="清除",CancelButtonText="取消" });
            prompt.Confirmed+=()=>{
                try {
                    StudioData.Clear();
                    settings=new();
                    cleared=true;
                    room.Quality(false);
                    CloseDialog();
                    message.Text="已清除本地数据";
                } catch(Exception) { message.Text="清除失败，请检查目录权限"; }
            };
            prompt.VisibilityChanged+=()=>{if (!prompt.Visible) prompt.QueueFree();};
            prompt.PopupCentered();
        },Soft);
        LabelAt(body,"试衣间  0.3.0    ·    Godot Engine",32,282,340,40,14,Muted);
        ActionAt(body,"许可",380,282,76,40,()=>{
            var popup=Put(this,new AcceptDialog { Title="开源许可和素材",OkButtonText="关闭" });
            var licenses = new System.Text.StringBuilder("人物三视图和材质来自项目提供的参考图，仅供当前版本试用。\n\n");
            licenses.AppendLine(Engine.GetLicenseText());
            foreach (var component in Engine.GetCopyrightInfo())
                licenses.AppendLine(component["name"].AsString()).AppendLine(component["parts"].ToString());
            foreach(var license in Engine.GetLicenseInfo()) licenses.AppendLine(license.Key.ToString()).AppendLine(license.Value.ToString());
            Put(popup,new TextEdit { Editable=false,WrapMode=TextEdit.LineWrappingMode.Boundary,Text=licenses.ToString() });
            popup.Confirmed+=popup.QueueFree;
            popup.PopupCentered(new Vector2I(790,540));
        },Soft);
    }

    private void ExportLog()
    {
        var dialog=Put(this,new FileDialog { Access=FileDialog.AccessEnum.Filesystem,
            FileMode=FileDialog.FileModeEnum.SaveFile,Title="导出本地诊断",CurrentFile="studio.log",
            CurrentDir=OS.GetSystemDir(OS.SystemDir.Documents),Filters=["*.log"] });
        dialog.FileSelected+=path=>{
            CloseDialog();
            try { StudioData.Export(path); message.Text="已导出诊断"; }
            catch(Exception) { message.Text="无法写入所选目录"; }
            dialog.QueueFree();
        };
        dialog.Canceled+=dialog.QueueFree;
        dialog.PopupCentered(new Vector2I(760,510));
    }

    private void Save()
    {
        if (cleared) return;
        if(GetWindow().Mode==Window.ModeEnum.Windowed)
            settings=settings with { Width=GetWindow().Size.X,Height=GetWindow().Size.Y };
        try { settings.Save(); }
        catch (Exception) { message.Text="设置保存失败"; }
    }

    public override void _Notification(int what)
    {
        if (what==NotificationWMCloseRequest) Save();
        if (what==NotificationWMSizeChanged && IsNodeReady())
            RenderingServer.SetRenderLoopEnabled(GetWindow().Mode!=Window.ModeEnum.Minimized);
    }

    public override void _Input(InputEvent e)
    {
        if (modal!=null && e.IsActionPressed("ui_cancel")) CloseDialog();
    }
}
