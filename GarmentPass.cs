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

    public void SetLook(string role,ImageTexture? sheet,Rect2[] regions,PackedScene?[] outfit,bool active)
    {
        dressed=active && sheet!=null;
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
            centers[i]=new Vector2(origins[i],Top+Height/2)-regions[i].GetCenter();
            var m=(ShaderMaterial)layers[i].Material;
            m.SetShaderParameter("sheet",sheet);
            m.SetShaderParameter("male",male);
            m.SetShaderParameter("column",i);
            m.SetShaderParameter("origin",origins[i]);
            m.SetShaderParameter("bounds",new Vector2(regions[i].Position.X,regions[i].End.X));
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
    internal bool Matches(string[] expected) => turns.All(turn=>
        turn.GetChildren().Select(n=>n.SceneFilePath).SequenceEqual(expected));

    // Only the garment layer is shaded. Hair and hands in front of the clothing
    // remain visible through cut-outs. Coordinates are in the original sheet.
    private const string Composite="""
shader_type canvas_item;
render_mode unshaded;
uniform sampler2D sheet : filter_linear_mipmap, repeat_disable;
uniform int column;
uniform bool male;
uniform float origin;
uniform vec2 bounds;

void fragment() {
    vec2 p=UV*vec2(1080.,924.)+vec2(origin-180.-360.*float(column),80.);
    float x=p.x-origin;
    float y=p.y;
    bool side=column==1;
    bool back=column==2;
    vec2 atlas=vec2(2336.,1056.);
    vec3 src=texture(sheet,p/atlas).rgb;
    vec4 cloth=texture(TEXTURE,UV);

    float hair=0.;
    if(!male && y<370. && (back || side)) {
        bool tail=side ? x>32. : abs(x)<39.;
        if(tail) hair=1.-smoothstep(.48,.8,src.r);
    }
    float hands=0.;
    float wrist=male?517.:502.;
    if(y>wrist && y<(male?599.:585.)) {
        if(side) {
            float t=smoothstep(wrist,wrist+33.,y);
            float tip=smoothstep(wrist+48.,male?587.:582.,y);
            float mid=mix(male?1156.:1139.,male?1155.:1136.,t);
            float radius=mix(11.5,male?16.:14.6,t);
            radius*=sqrt(1.-tip*tip);
            hands=1.-smoothstep(radius-1.,radius+.6,abs(p.x-mid));
        } else if(abs(x)>(male?70.:87.)) {
            // Include the light passing along the fingertips, but reject beige trouser fabric.
            hands=smoothstep(male?.102:.088,.156,src.r-src.b);
            if(male) {
                float inner=back?73.:74.;
                inner+=4.*(1.-smoothstep(522.,544.,y));
                hands*=smoothstep(inner,inner+2.,abs(x));
            }
        }
        hands*=smoothstep(wrist,wrist+3.,y);
    }
    // Clear only the footprint of the covered pieces. Keep the same studio
    // background gradient and retain the original contact shadow under the sole.
    float start=male?258.:252.;
    float end=male?982.:990.;
    bool inside=p.x>bounds.x+1. && p.x<bounds.y-1.;
    float clear=inside?smoothstep(start,start+12.,y)*(1.-smoothstep(end-2.,end+2.,y)):0.;
    if(male && y>=246. && y<285. && abs(x)<99.)
        clear=max(clear,smoothstep(.82,.92,src.b)*(1.-smoothstep(.08,.14,src.r-src.b)));
    float span=side?83.:(y<595.?132.:90.);
    if(y>920.) span=side?91.:84.;
    clear*=1.-smoothstep(span-10.,span,abs(x));
    float a=cloth.a+clear*(1.-cloth.a);
    if(a<.001) discard;
    float t=clamp((p.x-bounds.x)/(bounds.y-bounds.x),0.,1.);
    vec3 bg=mix(texture(sheet,vec2(bounds.x+4.,y)/atlas).rgb,
                texture(sheet,vec2(bounds.y-4.,y)/atlas).rgb,t);
    if (y>932.) {
        vec3 ground=mix(texture(sheet,vec2(bounds.x+4.,935.)/atlas).rgb,
                        texture(sheet,vec2(bounds.y-4.,935.)/atlas).rgb,t);
        float d=side?abs(x+18.):abs(abs(x)-(male?39.:34.));
        float shadow=exp(-pow(abs(y-end+2.)/8.,2.)-pow(d/(side?64.:34.),2.));
        bg=mix(bg,ground*(1.-.16*shadow),smoothstep(932.,956.,y));
    }
    if(!male && back && abs(x)<40. && y<375.) {
        float contact=1.-smoothstep(.40,.82,texture(sheet,(p-vec2(2.,3.))/atlas).r);
        cloth.rgb*=1.-.16*contact;
    }
    vec3 visible=(cloth.rgb*cloth.a+bg*clear*(1.-cloth.a))/a;
    COLOR=vec4(visible,a*(1.-max(hair,hands)));
}
""";
}
