using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static Godot.Control;

public static class StudioUI
{
    public static readonly Color Ink = new("292e2a"), Muted = new("717770"), Accent = new("385947"),
        Paper = new("fffefa"), Soft = new("f5f4ef"), Line = new("e7e6de");

    public static StyleBoxFlat Box(Color color, int radius=14, int border=0, Color? stroke=null)
    {
        var box = new StyleBoxFlat { BgColor=color, BorderColor=stroke??Line };
        box.SetCornerRadiusAll(radius);
        box.SetBorderWidthAll(border);
        return box;
    }

    public static T Put<T>(Node parent, T child) where T:Node
    {
        parent.AddChild(child);
        return child;
    }

    public static T Place<T>(Node parent,T child,float x,float y,float w,float h) where T:Control
    {
        parent.AddChild(child);
        child.Position = new Vector2(x,y);
        child.Size = new Vector2(w,h);
        return child;
    }

    public static Label LabelAt(Node parent,string text,float x,float y,float w,float h,
        int size=16, Color? color=null, bool bold=false, HorizontalAlignment align=HorizontalAlignment.Left)
    {
        var label = new Label {
            Text=text, MouseFilter=MouseFilterEnum.Ignore, HorizontalAlignment=align,
            VerticalAlignment=VerticalAlignment.Center, ClipText=true
        };
        label.AddThemeColorOverride("font_color",color??Ink);
        label.AddThemeFontSizeOverride("font_size",size);
        if (bold) label.AddThemeFontOverride("font",Bold);
        return Place(parent,label,x,y,w,h);
    }

    private static readonly SystemFont Bold = new() {
        FontNames=["Microsoft YaHei UI","Microsoft YaHei","Noto Sans CJK SC"], FontWeight=700
    };

    public static Panel Surface(Node parent,float x,float y,float w,float h,Color fill,int radius=14)
    {
        var panel = new Panel { MouseFilter=MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel",Box(fill,radius));
        return Place(parent,panel,x,y,w,h);
    }

    public static Button ActionAt(Node parent,string title,float x,float y,float w,float h,Action click,
        Color? fill=null, Color? color=null,int radius=12,int size=16)
    {
        var b = new Button { Text=title, MouseDefaultCursorShape=CursorShape.PointingHand };
        b.AddThemeFontSizeOverride("font_size",size);
        b.AddThemeStyleboxOverride("normal",Box(fill??Colors.Transparent,radius));
        b.AddThemeStyleboxOverride("hover",Box((fill??Soft).Darkened(.046f),radius));
        b.AddThemeStyleboxOverride("pressed",Box((fill??Soft).Darkened(.10f),radius));
        b.AddThemeStyleboxOverride("focus",Box(Colors.Transparent,radius,2,new Color("8ca996")));
        foreach (string key in new[] { "font_color","font_hover_color","font_pressed_color","font_focus_color" })
            b.AddThemeColorOverride(key,color??Ink);
        b.Pressed += click;
        return Place(parent,b,x,y,w,h);
    }

    public static void ClearChildren(Node root)
    {
        foreach (Node child in root.GetChildren())
        {
            root.RemoveChild(child);
            child.QueueFree();
        }
    }

    public static GradientTexture2D Glow(Color color)
    {
        var gradient=new Gradient { Offsets=[0,.37f,1], Colors=[color,new(color, color.A*.55f),new(color,0)] };
        return new GradientTexture2D { Gradient=gradient,Width=512,Height=256,Fill=GradientTexture2D.FillEnum.Radial,
            FillFrom=new Vector2(.5f,.5f),FillTo=new Vector2(1,.5f) };
    }
}

public partial class Thumbnails : Node
{
    private readonly Dictionary<string,Texture2D> images = new();
    private readonly Dictionary<string,List<TextureRect>> requests = new();
    private bool busy;
    public required DressingRoom Room { get; init; }
    public bool Busy => busy;

    private static bool Bake(string path) => OS.IsDebugBuild() &&
        (OS.GetCmdlineUserArgs().Contains("--bake") ||
        (path.StartsWith("res://assets/male/") && OS.GetCmdlineUserArgs().Contains("--bake-menswear")));

    public void Show(Node parent,string role,Piece item,float x,float y,float w,float h)
    {
        var target=StudioUI.Place(parent,new TextureRect {
            StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,
            ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter=MouseFilterEnum.Ignore
        },x,y,w,h);
        string path=DressingRoom.PathFor(role,item.Model);
        if(item.Art!=null && h<90) target.TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps;
        if (images.TryGetValue(path,out var image)) target.Texture=image;
        else
        {
            if(item.Art!=null)
            {
                using var single=new Image();
                if(single.LoadPngFromBuffer(Godot.FileAccess.GetFileAsBytes($"res://previews/{role}/{item.Art}"))==Error.Ok)
                {
                    single.Resize(480,480,Image.Interpolation.Lanczos);
                    single.GenerateMipmaps();
                    target.Texture=images[path]=ImageTexture.CreateFromImage(single);
                    return;
                }
            }
            string preview = $"res://previews/{role}/{item.Model}.webp";
            if (Godot.FileAccess.FileExists(preview) && !Bake(path))
            {
                using var photo=new Image();
                if (photo.LoadWebpFromBuffer(Godot.FileAccess.GetFileAsBytes(preview))==Error.Ok)
                {
                    target.Texture=images[path]=ImageTexture.CreateFromImage(photo);
                    return;
                }
            }
            if (DisplayServer.GetName()=="headless") return;
            if (!requests.TryGetValue(path,out var targets)) requests[path]=targets=[];
            targets.Add(target);
            if (!busy) _ = RenderQueue();
        }
    }

    // A soft, offset silhouette leaves the beige card visible around the garment.
    private static Image ProductPreview(Image render)
    {
        render.Convert(Image.Format.Rgba8);
        using var mask=render.Duplicate() as Image;
        mask!.Resize(34,34,Image.Interpolation.Trilinear);
        var shadow=Image.CreateEmpty(34,34,false,Image.Format.Rgba8);
        for(int y=0;y<33;y++)
        for(int x=0;x<34;x++)
        {
            float coverage=0;
            for(int dx=-1;dx<=1;dx++)
            for(int dy=-1;dy<=1;dy++)
                coverage+=mask.GetPixel(Math.Clamp(x+dx,0,33),Math.Clamp(y+dy,0,33)).A;
            shadow.SetPixel(x,y+1,new Color(.37f,.29f,.24f,coverage*.009f));
        }
        shadow.Resize(render.GetWidth(),render.GetHeight(),Image.Interpolation.Bilinear);
        shadow.BlendRect(render,new Rect2I(Vector2I.Zero,render.GetSize()),Vector2I.Zero);
        shadow.FixAlphaEdges();
        return shadow;
    }

    // A single offscreen camera produces transparent product photos from the actual outfit meshes.
    private async Task RenderQueue()
    {
        busy=true;
        var vp = new SubViewport { Size=new Vector2I(480,480), OwnWorld3D=true, TransparentBg=true,
            RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled, Msaa3D=Viewport.Msaa.Msaa4X };
        AddChild(vp);
        DressingRoom.Light(vp);
        var camera=new Camera3D { Projection=Camera3D.ProjectionType.Orthogonal };
        vp.AddChild(camera);
        while (requests.Count > 0)
        {
            var (path,targets)=requests.First();
            var scene=await Room.LoadModel(path);
            if (scene!=null && targets.Any(IsInstanceValid))
            {
                var model=scene.Instantiate<Node3D>();
                vp.AddChild(model);
                var mesh=model as MeshInstance3D ?? model.FindChildren("*","MeshInstance3D").OfType<MeshInstance3D>().First();
                Aabb box=mesh.GlobalTransform*mesh.GetAabb();
                bool bag=path.EndsWith("bag.scn");
                camera.Size=Mathf.Max(bag?box.Size.Z:box.Size.X,box.Size.Y)*1.14f;
                camera.LookAtFromPosition(box.GetCenter()+(bag?Vector3.Right:Vector3.Back)*24,box.GetCenter(),Vector3.Up);
                vp.RenderTargetUpdateMode=SubViewport.UpdateMode.Once;
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var render=vp.GetTexture().GetImage();
                using var snapshot=ProductPreview(render);
                #if DEBUG
                if(Bake(path))
                {
                    var output=path.Replace("res://assets/","res://previews/").Replace(".scn",".webp");
                    DirAccess.MakeDirRecursiveAbsolute(output.GetBaseDir());
                    snapshot.SaveWebp(output);
                }
                #endif
                var texture=ImageTexture.CreateFromImage(snapshot);
                images[path]=texture;
                foreach (var target in targets.Where(IsInstanceValid)) target.Texture=texture;
                vp.RemoveChild(model);
                model.QueueFree();
            }
            requests.Remove(path);
        }
        vp.QueueFree();
        busy=false;
    }
}
