using Godot;
using System;
using System.Linq;

// Orthographic clothing pass registered to the reference atlas. A single depth
// buffer handles sleeve/torso, hem/waist and footwear intersections for all views.
internal sealed partial class GarmentPass : SubViewport
{
    private const int Column=360, Height=924, Top=80;
    private readonly Camera3D camera=new() { Projection=Camera3D.ProjectionType.Orthogonal };
    private readonly Node3D[] turns=[new(),new(),new()];
    private readonly TextureRect[] layers=[new(),new(),new()];
    private readonly Shader compositor=new() { Code=Composite };
    private readonly Vector2[] centers=new Vector2[3];
    private bool dressed;

    public void Setup(SubViewport parent)
    {
        Size=new Vector2I(3*Column,Height);
        TransparentBg=true;
        OwnWorld3D=true;
        Msaa3D=Msaa.Msaa4X;
        RenderTargetUpdateMode=UpdateMode.Disabled;
        parent.AddChild(this);
        AddChild(camera);
        DressingRoom.Light(this);
        camera.Position=new Vector3(0,0,26);
        for (int i=0;i<3;i++)
        {
            AddChild(turns[i]);
            turns[i].Rotation=new Vector3(0,i==0?0:i==1?-Mathf.Pi/2:Mathf.Pi,0);
            var layer=layers[i];
            layer.MouseFilter=Control.MouseFilterEnum.Ignore;
            layer.ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize;
            layer.Texture=new AtlasTexture { Atlas=GetTexture(),Region=new Rect2(Column*i,0,Column,Height) };
            layer.Material=new ShaderMaterial { Shader=compositor };
            layer.Visible=false;
            parent.AddChild(layer);
        }
    }

    public void SetLook(string role,ImageTexture? sheet,Rect2[] regions,PackedScene?[] outfit,Look? look,
                        Mesh? skin, ShaderMaterial? exposure)
    {
        dressed=look!=null && sheet!=null;
        bool male=role=="male";
        float floor=male?982:989;
        float scale=male?56.9f:57.6f;
        camera.Size=Height/scale;
        camera.Position=new Vector3(0,(floor-Top-Height/2)/scale-8.04f,26);
        float[] origins=male?[451,1164,1903]:[447,1156,1902];
        for(int i=0;i<3;i++)
        {
            var turn=turns[i];
            foreach(Node node in turn.GetChildren())
            {
                turn.RemoveChild(node);
                node.QueueFree();
            }
            if(!dressed || sheet==null) continue;
            turn.Position=new Vector3((i-1)*Column/scale,0,0);
            foreach(var model in outfit.Skip(1)) turn.AddChild(model!.Instantiate());
            if(exposure!=null)
                turn.GetChild(0).AddChild(new MeshInstance3D { Mesh=skin, MaterialOverride=exposure });
            // The exposed ankle is 14 atlas pixels behind the side-view trouser cuff.
            if(look?.Bottom.Model=="pleated" && i==1) turn.GetChild<Node3D>(2).Position+=Vector3.Forward*(14f/scale);
            centers[i]=new Vector2(origins[i],Top+Height/2)-regions[i].GetCenter();
            var m=(ShaderMaterial)layers[i].Material;
            m.SetShaderParameter("sheet",sheet);
            m.SetShaderParameter("male",male);
            m.SetShaderParameter("layered",look?.Top.Set>0);
            m.SetShaderParameter("column",i);
            m.SetShaderParameter("origin",origins[i]);
        }
        RenderTargetUpdateMode=dressed?UpdateMode.Once:UpdateMode.Disabled;
    }

    public void Layout(TextureRect[] portraits)
    {
        for(int i=0;i<3;i++)
        {
            var layer=layers[i];
            var card=portraits[i];
            layer.Visible=card.Visible && dressed;
            if(!layer.Visible) continue;
            var frame=card.Texture.GetSize();
            float scale=Mathf.Min(card.Size.X/frame.X,card.Size.Y/frame.Y);
            layer.Size=new Vector2(Column,Height)*scale;
            layer.Position=card.Position+card.Size/2+centers[i]*scale-layer.Size/2;
        }
    }

    internal int VisibleCount => layers.Count(layer=>layer.Visible);
    internal bool IsOnlyVisible(int i) => VisibleCount==1 && layers[i].Visible;
    internal bool Matches(string[] expected) => turns.All(turn=>
        turn.GetChildren().Select(n=>n.SceneFilePath).SequenceEqual(expected));

    // Only the garment layer is shaded. Hair and hands in front of the clothing
    // remain visible through cut-outs. Coordinates are in the original sheet.
    internal const string Occlusion="""

vec2 occlusion(vec2 p,vec3 src,int view,bool man) {
    bool side=view==1;
    bool back=view==2;
    float centerX=side?(man?1164.:1156.):back?(man?1903.:1902.):(man?451.:447.);
    float x=p.x-centerX;
    float y=p.y;
    float hair=0.;
    if(!man && y<370. && (back || side)) {
        bool tail=side ? x>32. : abs(x)<39.;
        if(tail) hair=1.-smoothstep(.48,.8,src.r);
    }
    float hands=0.;
    float wrist=man?517.:502.;
    if(y>wrist && y<(man?599.:585.)) {
        if(side) {
            float t=smoothstep(wrist,wrist+33.,y);
            float tip=smoothstep(wrist+48.,man?587.:582.,y);
            float mid=mix(man?1156.:1139.,man?1155.:1136.,t);
            float radius=mix(11.5,man?16.:14.6,t);
            radius*=sqrt(1.-tip*tip);
            hands=1.-smoothstep(radius-1.,radius+.6,abs(p.x-mid));
        } else if(abs(x)>(man?70.:87.)) {
            // Include the light passing along the fingertips, but reject beige trouser fabric.
            hands=smoothstep(man?.102:.088,.156,src.r-src.b);
            if(man) {
                float inner=back?73.:74.;
                inner+=4.*(1.-smoothstep(522.,544.,y));
                hands*=smoothstep(inner,inner+2.,abs(x));
            }
        }
        hands*=smoothstep(wrist,wrist+3.,y);
    }
    float start=man?258.:252.;
    float clear=smoothstep(start,start+12.,y);
    if(man && y>=246. && y<285. && abs(x)<99.)
        clear=max(clear,smoothstep(.82,.92,src.b)*(1.-smoothstep(.08,.14,src.r-src.b)));
    return vec2(clear,max(hair,hands));
}

""";

    private const string Composite="""
shader_type canvas_item;
render_mode unshaded;
uniform sampler2D sheet : filter_linear_mipmap, repeat_disable;
uniform int column;
uniform bool male;
uniform bool layered;
uniform float origin;
""" + Occlusion + """

void fragment() {
    vec2 p=UV*vec2(1080.,924.)+vec2(origin-180.-360.*float(column),80.);
    float x=p.x-origin;
    float y=p.y;
    bool back=column==2;
    vec2 atlas=vec2(2336.,1056.);
    vec3 src=texture(sheet,p/atlas).rgb;
    vec4 cloth=texture(TEXTURE,UV);

    if(cloth.a<.001) discard;
    float foreground=occlusion(p,src,column,male).y;
    // The back of a collar sits behind the neck in the front portrait.
    if(layered && column==0 && y>214. && y<276.) {
        float radius=male?24.:20.;
        float end=male?257.:255.;
        float neck=(1.-smoothstep(radius,radius+3.,abs(x)))*(1.-smoothstep(end-2.,end,y));
        foreground=max(foreground,neck);
    }
    if(!male && back && abs(x)<40. && y<375.) {
        float contact=1.-smoothstep(.40,.82,texture(sheet,(p-vec2(2.,3.))/atlas).r);
        cloth.rgb*=1.-.16*contact;
    }
    COLOR=vec4(cloth.rgb,cloth.a*(1.-foreground));
}
""";
}
