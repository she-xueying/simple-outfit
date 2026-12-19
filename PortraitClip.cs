using Godot;
using System;

// Screen-space clipping only. Atlas coordinates are shared with the fitting pass.
// The original atlas, its RGB samples and the 3D material are never rewritten.
internal static class PortraitClip
{
    public static ShaderMaterial Create(bool male,int column,Rect2 frame)
    {
        var material=new ShaderMaterial { Shader=new Shader { Code=Code } };
        material.SetShaderParameter("male",male);
        material.SetShaderParameter("column",column);
        material.SetShaderParameter("frame",new Vector4(frame.Position.X,frame.Position.Y,frame.Size.X,frame.Size.Y));
        material.SetShaderParameter("coverage",Coverage(male,column,(Rect2I)frame));
        return material;
    }

    // Pale fabric can match the studio wall. Protect those spans using linear
    // guides in source coordinates, independent of window size and scaling.
    private static ImageTexture Coverage(bool male,int column,Rect2I rect)
    {
        var bytes=new byte[rect.Size.X*rect.Size.Y];
        void Span(params (int y,int left,int right)[] rows)
        {
            for(int i=1;i<rows.Length;i++)
            {
                var a=rows[i-1];
                var b=rows[i];
                for(int y=a.y;y<b.y;y++)
                {
                    float t=(y+.5f-a.y)/(b.y-a.y);
                    float l=Mathf.Lerp(a.left,b.left,t);
                    float r=Mathf.Lerp(a.right,b.right,t);
                    for(int x=(int)l;x<r;x++)
                    {
                        int j=(y-rect.Position.Y)*rect.Size.X+x-rect.Position.X;
                        float alpha=Mathf.Clamp(Mathf.Min(x+1-l,r-x),0,1);
                        bytes[j]=Math.Max(bytes[j],(byte)(255*alpha));
                    }
                }
            }
        }
        if(!male && column==0)
        {
            Span((259,396,498),(291,394,501),(333,390,506),(385,398,496),
                (414,395,501),(448,380,516),(489,370,524),(535,365,528),(550,381,513));
            Span((917,405,428),(932,402,434),(954,394,436),(972,385,435),(985,386,435),(989,389,431));
            Span((917,466,488),(932,460,490),(951,458,496),(973,457,504),(986,458,504),(989,461,501));
        }
        if(!male && column==1)
        {
            Span((255,1151,1176),(271,1140,1185),(295,1134,1191),(314,1111,1192),
                (334,1097,1191),(348,1096,1190),(386,1106,1184),(412,1107,1183),
                (435,1101,1190),(465,1101,1202),(500,1106,1209),(536,1108,1202),(547,1111,1196));
            Span((932,1152,1194),(940,1136,1200),(950,1118,1203),(959,1089,1204),
                (965,1082,1205),(981,1080,1206),(987,1095,1206),(989,1110,1154));
        }
        if(!male && column==2)
        {
            Span((258,1850,1953),(290,1852,1954),(327,1849,1956),(381,1854,1950),
                (416,1852,1954),(451,1838,1967),(485,1827,1976),(537,1822,1982),(554,1840,1964));
            Span((927,1859,1884),(947,1854,1889),(970,1841,1890),(985,1843,1890),(989,1851,1886));
            Span((925,1922,1946),(946,1915,1952),(969,1913,1962),(984,1914,1962),(989,1919,1950));
        }
        if(male && column==0)
        {
            Span((248,420,486),(260,395,513),(273,370,540),(284,360,547),(299,354,553),
                (335,345,562),(369,337,569),(381,369,537));
            Span((362,389,520),(423,386,520),(510,378,525),(537,377,525),(576,378,524));
            Span((553,378,452),(585,378,450),(631,378,445),(696,382,439),(745,384,435),
                (786,383,433),(845,386,433),(903,390,433),(930,392,432));
            Span((553,451,524),(586,453,524),(633,458,522),(691,464,520),(742,468,516),
                (799,468,517),(850,469,516),(905,470,512),(930,469,509));
            Span((934,404,429),(945,397,432),(964,380,429),(978,377,428),(982,382,421));
            Span((935,471,496),(947,469,504),(965,467,522),(979,468,523),(982,480,517));
        }
        if(male && column==1)
        {
            Span((248,1177,1201),(262,1157,1213),(283,1148,1221),(321,1130,1226),
                (351,1124,1227),(420,1122,1227),(481,1117,1227),(533,1111,1227),
                (535,1118,1217),(587,1123,1204),(640,1132,1201),(690,1136,1200),
                (751,1146,1206),(812,1153,1211),(885,1158,1209),(929,1156,1208));
            Span((929,1156,1204),(942,1132,1209),(954,1112,1212),(962,1095,1212),
                (975,1093,1213),(980,1108,1212),(982,1117,1166));
        }
        if(male && column==2)
        {
            Span((246,1878,1935),(255,1855,1951),(270,1824,1987),(281,1813,1997),
                (300,1807,2003),(342,1798,2012),(369,1792,2016),(380,1833,1985));
            Span((360,1846,1965),(410,1843,1966),(477,1836,1971),(536,1833,1977),(581,1834,1975));
            Span((562,1834,1907),(592,1833,1905),(634,1834,1900),(686,1835,1895),
                (740,1838,1889),(784,1837,1887),(843,1839,1887),(938,1846,1886));
            Span((562,1903,1976),(591,1908,1975),(637,1912,1975),(692,1918,1974),
                (752,1921,1969),(801,1920,1970),(868,1921,1967),(939,1922,1962));
            Span((937,1851,1883),(948,1846,1887),(965,1832,1887),(978,1832,1886),(982,1854,1883));
            Span((937,1928,1956),(949,1923,1965),(966,1921,1974),(978,1922,1975),(982,1927,1956));
        }
        using var mask=Image.CreateFromData(rect.Size.X,rect.Size.Y,false,Image.Format.R8,bytes);
        mask.GenerateMipmaps();
        return ImageTexture.CreateFromImage(mask);
    }

    private const string Code="""
shader_type canvas_item;
render_mode unshaded;
uniform sampler2D coverage : filter_linear_mipmap, repeat_disable;
uniform vec4 frame;
uniform bool male;
uniform int column;
uniform bool dressed;
uniform bool skirt;
""" + GarmentPass.Occlusion + """
void fragment() {
    vec2 p=UV*vec2(2336.,1056.);
    vec3 src=texture(TEXTURE,UV).rgb;
    float mask=texture(coverage,(p-frame.xy)/frame.zw).r;
    float skin=smoothstep(.081,.116,src.r-src.b);
    if(!male && p.y>550. && p.y<675.) skin=smoothstep(.106,.135,src.r-src.b);
    float hair=1.-smoothstep(.77,.84,src.r);
    float white=smoothstep(.909,.942,src.g);
    if(p.y<935.) mask=max(mask,skin);
    if(p.y<365.) mask=max(mask,hair);
    if(p.y>245. && p.y<(male?979.:986.)) mask=max(mask,white);
    // The lower leg stays in the original portrait between the hem and shoe.
    if(dressed && !(skirt && p.y>698. && p.y<929.)) {
        vec2 cut=occlusion(p,src,column,male);
        mask*=1.-cut.x*(1.-cut.y);
    }
    COLOR=vec4(src,mask);
}
""";
}
