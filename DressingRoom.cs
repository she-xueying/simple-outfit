using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

public partial class DressingRoom : SubViewportContainer
{
    private readonly SubViewport viewport = new() { TransparentBg = true, OwnWorld3D = true };
    private readonly Camera3D camera = new() { Projection = Camera3D.ProjectionType.Orthogonal };
    private static readonly float[] Angles = [0, -Mathf.Pi/2, Mathf.Pi];
    private readonly Node3D[] views = [new(), new(), new()];
    private readonly TextureRect[] portraits = [new(), new(), new()];
    private readonly Dictionary<string,ImageTexture> sheets = new();
    private readonly GarmentPass garments=new();
    private readonly Dictionary<(string,int),ShaderMaterial> clips=new();
    private string? currentRole;
    internal int FixedView { get; private set; } = 0;
    internal bool ShowReference => FixedView>=0 && UseReferenceCards && portraits[FixedView].Texture!=null;
    internal bool UseReferenceCards { get; init; } = true;
    private readonly Dictionary<string, PackedScene> cache = new();
    private readonly Queue<string> recent = new();
    private readonly Dictionary<string, Task<PackedScene?>> pending = new();
    private float yaw, pitch, zoom, focus;
    private bool dragging;
    private Vector2 dragTravel;
    private int generation;
    internal event Action? ViewChanged;
    // Only the offline model sheet exporter displays the three angles together.
    private bool ThreeViews => !UseReferenceCards;
    internal float Unit => Size.Y / camera.Size;
    internal float Ground => Size.Y / 2 + (8.04f+focus)*Unit;
    internal bool ShowShadow => zoom==1 && pitch==0;
    internal float ZoomFactor => zoom;
    internal float RotationAngle => yaw;
    internal void Rotate(float angle)
    {
        FixedView=-1;
        yaw=angle;
        UpdateCamera();
    }

    public static string PathFor(string role, string model) => $"res://assets/{role}/{model}.scn";

    public static void Light(SubViewport vp)
    {
        var env = new Godot.Environment {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Transparent,
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color("fffaf8"), AmbientLightEnergy = .53f
        };
        vp.AddChild(new WorldEnvironment { Environment = env });
        void Key(Vector3 position, float energy, string color)
        {
            var light = new DirectionalLight3D { LightEnergy = energy, LightColor = new Color(color) };
            vp.AddChild(light);
            light.LookAtFromPosition(position, Vector3.Zero, Vector3.Up);
        }
        Key(new Vector3(-6,8,7),.47f,"fffbf9");
        Key(new Vector3(6,2,3),.18f,"f4f6ff");
        Key(new Vector3(2,5,-6),.47f,"fff8f3");
    }

    public override void _Ready()
    {
        Stretch = true;
        MouseDefaultCursorShape = CursorShape.Drag;
        AddChild(viewport);
        viewport.AddChild(camera);
        foreach (var view in views) viewport.AddChild(view);
        foreach(var portrait in portraits)
        {
            portrait.ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize;
            portrait.StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered;
            portrait.TextureFilter=TextureFilterEnum.LinearWithMipmaps;
            portrait.MouseFilter=MouseFilterEnum.Ignore;
            viewport.AddChild(portrait);
        }
        if(UseReferenceCards) garments.Setup(viewport);
        Light(viewport);
        Resized += UpdateCamera;
        ResetView();
    }

    public void Quality(bool low)
    {
        viewport.Scaling3DScale = low ? .75f : 1;
        viewport.Msaa3D = low ? Viewport.Msaa.Disabled : Viewport.Msaa.Msaa4X;
    }

    public void ResetView() => SelectView(0);

    public void SelectView(int index)
    {
        dragging=false;
        FixedView=index;
        yaw=Angles[index];
        pitch = 0;
        focus = -.395f;
        zoom = 1;
        UpdateCamera();
    }

    public void Zoom(float amount, float cursor = .5f)
    {
        if (zoom==1 && amount<=1) return;
        FixedView=-1;
        float previous = zoom;
        zoom = Mathf.Clamp(zoom*amount,1,3.6f);
        focus += (.5f-cursor)*16.28f*(1/previous-1/zoom);
        float limit = 8.14f*(1-1/zoom);
        focus = Mathf.Clamp(focus,-.395f-limit,-.395f+limit);
        UpdateCamera();
    }

    private void UpdateCamera()
    {
        if (Size.X<=0 || Size.Y<=0) return;
        camera.Size = ThreeViews ? Mathf.Max(16.28f, 18.3f*Size.Y/Size.X) : 16.28f / zoom;
        float width=ThreeViews ? Size.X/3 : Size.X;
        for (int i=0;i<views.Length;i++)
        {
            views[i].Visible = !ShowReference && (ThreeViews || i==0);
            portraits[i].Visible=ShowReference && i==FixedView;
            portraits[i].Size=new Vector2(width-26,15.65f*Unit);
            portraits[i].Position=new Vector2(13,(Size.Y-portraits[i].Size.Y)/2);
            views[i].Position = ThreeViews ? new Vector3((i-1)*Size.X/(3*Unit),0,0) : Vector3.Zero;
            views[i].Rotation = new Vector3(0,ThreeViews ? Angles[i] : yaw,0);
        }
        if(UseReferenceCards) garments.Layout(portraits);
        ViewChanged?.Invoke();
        var target = new Vector3(0,focus,0);
        camera.LookAtFromPosition(target+new Vector3(0,Mathf.Sin(pitch),Mathf.Cos(pitch))*26,target,Vector3.Up);
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton b)
        {
            if (b.ButtonIndex == MouseButton.Left)
            {
                dragging=b.Pressed;
                dragTravel=Vector2.Zero;
            }
            if (b.Pressed && b.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp)
                Zoom(b.ButtonIndex == MouseButton.WheelUp ? 1.16f : 1/1.16f, b.Position.Y / Size.Y);
        }
        if (e is InputEventMouseMotion m && dragging && m.ButtonMask.HasFlag(MouseButtonMask.Left))
        {
            var delta=m.Relative;
            if(FixedView>=0)
            {
                dragTravel+=delta;
                if(dragTravel.LengthSquared()<9) return;
                delta=dragTravel;
                FixedView=-1;
            }
            yaw = Mathf.Wrap(yaw+delta.X*Mathf.Tau/Mathf.Min(Size.X*.9f,700),-Mathf.Pi,Mathf.Pi);
            pitch = Mathf.Clamp(pitch+delta.Y*.004f,-.22f,.24f);
            UpdateCamera();
        }
    }

    private async Task<PackedScene?> ReadModel(string path)
    {
        if (!ResourceLoader.Exists(path) ||
            ResourceLoader.LoadThreadedRequest(path, "PackedScene") != Error.Ok) return null;
        while (ResourceLoader.LoadThreadedGetStatus(path) == ResourceLoader.ThreadLoadStatus.InProgress)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        return ResourceLoader.LoadThreadedGet(path) as PackedScene;
    }

    public async Task<PackedScene?> LoadModel(string path)
    {
        if (cache.TryGetValue(path,out var saved)) return saved;
        if (pending.TryGetValue(path,out var task)) return await task;
        task = ReadModel(path);
        pending[path] = task;
        var model = await task;
        pending.Remove(path);
        if (model != null)
        {
            cache[path] = model;
            recent.Enqueue(path);
            while (recent.Count > 14) cache.Remove(recent.Dequeue());
        }
        return model;
    }

    public void Cancel() => generation++;

    private ImageTexture? Sheet(string role)
    {
        if (sheets.TryGetValue(role,out var texture)) return texture;
        string path=$"res://data/reference/{role}.png";
        if (!FileAccess.FileExists(path)) return null;
        using var data=new Image();
        if (data.LoadPngFromBuffer(FileAccess.GetFileAsBytes(path))!=Error.Ok ||
            data.GetSize()!=new Vector2I(2336,1056)) return null;
        data.GenerateMipmaps();
        return sheets[role]=ImageTexture.CreateFromImage(data);
    }

    // Free rotation shares the original, unmodified mesh. The extra pass belongs
    // to the skirt and exposes only the part normally masked by trousers.
    private readonly ShaderMaterial hemVisibility=new() { Shader=new Shader { Code="""
        shader_type spatial;
        render_mode cull_disabled;
        varying float height;
        void vertex() { height=VERTEX.y; }
        void fragment() {
            if(height > -2.96 || height < -7.12) discard;
            ALBEDO=COLOR.rgb;
            ROUGHNESS=1.;
            SPECULAR=.16;
        }
        """ } };

    // Reveal the existing body only where a shorter hem or sleeve needs it.
    // The clipping material belongs to this outfit, never to the avatar.
    private readonly Shader exposedSkin=new() { Code="""
        shader_type spatial;
        render_mode cull_disabled;
        uniform float leg_start;
        uniform float arm_start;
        uniform bool cami;
        varying vec3 pos;
        void vertex() { pos=VERTEX; }
        void fragment() {
            float y=pos.y;
            bool legs=y<leg_start && y> -7.21;
            float x=abs(pos.x);
            float edge=cami?mix(.91,1.10,smoothstep(0.,.68,3.62-y)):1.10;
            bool arms=y<arm_start && y> -.02 && x>edge;
            float collar=3.84+.16*smoothstep(0.,.68,x)-.59*smoothstep(.69,.96,x);
            bool shoulders=cami && y>collar && y<4.74;
            if(!(legs || arms || shoulders)) discard;
            ALBEDO=COLOR.rgb;
            ROUGHNESS=1.;
            SPECULAR=.16;
        }
        """ };

    private ShaderMaterial? Exposure(Look? look)
    {
        if(look==null) return null;
        float leg=look.Bottom.Model switch { "ref_shorts"=>-2.25f, "ref_jog"=>-6.37f, _=>-10 };
        float arm=(look.Outer??look.Top).Model switch {
            "ref_varsity"=>1.18f, "ref_white" or "ref_grey"=>2.85f, "ref_tank"=>4.68f, _=>-10 };
        bool cami=look.Top.Model=="ref_tank";
        if(leg== -10 && arm== -10 && !cami) return null;
        var mat=new ShaderMaterial { Shader=exposedSkin };
        mat.SetShaderParameter("leg_start",leg);
        mat.SetShaderParameter("arm_start",arm);
        mat.SetShaderParameter("cami",cami);
        return mat;
    }

    public async Task<bool> Wear(string role, Look? look)
    {
        if(look!=null && look.Pieces.Any(p=>!p.Roles.Contains(role))) return false;
        int request = ++generation;
        var names = look == null ? new[] { "person","feet","base_top","base_bottom" }
            : look.Pieces.Select(p=>p.Model).Prepend("person").ToArray();
        var models = await Task.WhenAll(names.Select(n=>LoadModel(PathFor(role,n))));
        if (request != generation || models.Any(p => p == null)) return false;
        var sheet=Sheet(role);
        Rect2[] regions=role=="female"
            ? [new(313,95,262,902),new(1051,95,241,902),new(1772,95,255,902)]
            : [new(317,98,258,898),new(1051,98,240,898),new(1772,98,253,898)];
        bool samePerson=currentRole==role;
        if(!samePerson)
            for(int i=0;i<3;i++)
            {
                portraits[i].Texture=UseReferenceCards && sheet!=null
                    ? new AtlasTexture { Atlas=sheet,Region=regions[i],FilterClip=true } : null;
                if (portraits[i].Texture!=null)
                {
                    if(!clips.TryGetValue((role,i),out var clip))
                        clips[(role,i)]=clip=PortraitClip.Create(role=="male",i,regions[i]);
                    portraits[i].Material=clip;
                }
            }
        bool skirt=look?.Bottom.Model=="pleated";
        if(UseReferenceCards)
        {
            foreach(var portrait in portraits)
                if(portrait.Material is ShaderMaterial clip)
                {
                    clip.SetShaderParameter("dressed",look!=null);
                    clip.SetShaderParameter("skirt",skirt);
                }
        }
        var exposure=Exposure(look);
        Mesh? skin=null;
        // All three instances share the same packed mesh resources. Commit the complete
        // outfit in one frame, only after every part has loaded for this generation.
        foreach (var view in views)
        {
            foreach (Node node in view.GetChildren().Skip(samePerson?1:0))
            {
                view.RemoveChild(node);
                node.QueueFree();
            }
            for (int i=0;i<models.Length;i++)
            {
                bool keep=i==0 && samePerson;
                var node=keep?view.GetChild(0):models[i]!.Instantiate();
                if(!keep) view.AddChild(node);
                if(i!=0) continue;
                var body=node as MeshInstance3D ??
                    node.FindChildren("*","MeshInstance3D").OfType<MeshInstance3D>().Single();
                if (body.MaterialOverride is ShaderMaterial material)
                {
                    if(sheet!=null) material.SetShaderParameter("sheet",sheet);
                    material.SetShaderParameter("has_sheet",sheet!=null);
                }
                body.SetInstanceShaderParameter("wearing",look!=null);
                skin=body.Mesh;
            }
            if(exposure!=null)
                view.GetChild(1).AddChild(new MeshInstance3D { Mesh=skin, MaterialOverride=exposure });
            if(skirt)
            {
                var person=view.GetChild(0);
                var original=person as MeshInstance3D ??
                    person.FindChildren("*","MeshInstance3D").OfType<MeshInstance3D>().Single();
                var garment=view.GetChild<Node3D>(2);
                garment.AddChild(new MeshInstance3D {
                    Mesh=original.Mesh,MaterialOverride=hemVisibility,
                    Transform=garment.GlobalTransform.AffineInverse()*original.GlobalTransform
                });
            }
        }
        if(UseReferenceCards)
            garments.SetLook(role,sheet,regions,models,look,skin,exposure);
        currentRole=role;
        UpdateCamera();
        return true;
    }

#if DEBUG
    internal int VisibleModels => portraits.Count(p=>p.Visible)+views.Count(v=>v.Visible);
    internal bool LayersHidden => garments.VisibleCount==0;
    internal Rect2I PortraitHead(int i)
    {
        var portrait=portraits[i];
        var frame=portrait.Texture.GetSize();
        var scale=Mathf.Min(portrait.Size.X/frame.X,portrait.Size.Y/frame.Y);
        var center=GlobalPosition+portrait.Position+portrait.Size/2;
        return new Rect2I((Vector2I)(center-new Vector2(82,frame.Y/2-5)*scale),
                          (Vector2I)(new Vector2(164,130)*scale));
    }
    internal ulong[] BodyIds() => views.Select(v=>v.GetChild(0).GetInstanceId()).ToArray();
    internal bool MatchesClothing(Look l,string role) => ShowReference && garments.IsOnlyVisible(FixedView) &&
        garments.Matches(l.Pieces.Select(p=>PathFor(role,p.Model)).ToArray());
    internal bool HasOutfit(string role, params string[] pieces) =>
        views.All(view => view.GetChildren().Select(node => node.SceneFilePath)
            .SequenceEqual(pieces.Select(piece => PathFor(role,piece))));
#endif

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut) dragging = false;
    }
}
