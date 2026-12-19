extends SceneTree

# Local coordinates stay fixed on the continuous mesh as the model rotates.
func fit_skin(root: Node, role: String) -> void:
    var body: MeshInstance3D = root if root is MeshInstance3D else root.find_children("*","MeshInstance3D")[0]
    var mat = ShaderMaterial.new()
    mat.shader = Shader.new()
    mat.shader.code = """
shader_type spatial;
render_mode cull_disabled;
instance uniform bool wearing;
uniform bool male;
uniform bool has_sheet;
uniform sampler2D sheet : source_color,filter_linear_mipmap,repeat_disable;
varying vec3 pos;
void vertex() {
    pos=VERTEX;
}
vec3 sample_view(float x,float y) {
    return texture(sheet,vec2(x,y)/vec2(2336.,1056.)).rgb;
}
void fragment() {
    float x=abs(pos.x);
    float y=pos.y;
    // Preserve the hair, fingers and visible forearms. Both looks use the same body.
    bool hands=x>1.36 && y<(male ? .30 : .495);
    bool hidden=wearing ? !hands && y<4.706 :
        (male ? y<4.668 && !(x>mix(1.387,1.183,smoothstep(.65,1.47,y)) && y<3.15) :
        (x<1.295 && y>-.31 && y<2.63));
    if (hidden && pos.z>-.794) discard;
    ALBEDO = COLOR.rgb;
    if (has_sheet && y>5.185) {
        float row=male ? 113.+(7.25-y)*56.9 : 107.+(7.25-y)*59.25;
        float level=clamp(row,male ? 118. : 112.,male ? 229. : 226.);
        vec3 front=sample_view(male ? 451.+pos.x*56.5 : 447.+pos.x*58.8,level);
        vec3 side=sample_view(male ? 1167.-pos.z*53. : 1157.-pos.z*53.,level);
        vec3 back=sample_view(male ? 1904.-pos.x*55. : 1902.-pos.x*56.,level);
        float facing=(pos.z-.068)/max(length(vec2(pos.x,pos.z-.068)),.01);
        vec3 pigment=mix(side,front,smoothstep(.307,.649,facing));
        pigment=mix(pigment,back,smoothstep(.47,.88,-facing));
        float face=smoothstep(5.221,5.36,y)*(1.-smoothstep(7.10,7.228,y));
        if (COLOR.r<.4) {
            // Keep light from the atlas background off the hair silhouette.
            face*=1.-smoothstep(.15,.37,pigment.g);
            face*=smoothstep(5.44,5.68,y);
            face*=max(smoothstep(6.21,6.46,y),smoothstep(.37,.55,abs(pos.z)));
        } else {
            face*=smoothstep(.157,.341,pos.z);
            face*=max(smoothstep(5.57,5.84,y),smoothstep(.38,.66,pos.z));
            float ear=(1.-smoothstep(.72,1.14,length(vec2((pos.z-.053)/.124,(y-5.917)/.178))))*smoothstep(.63,.70,x);
            if (ear>.001) {
                pigment=sample_view((male ? 1175. : 1164.)-56.*(pos.z-.053),(male ? 187. : 183.)-57.*(y-5.917));
                face=ear*.82;
            }
        }
        vec3 surface=mix(COLOR.rgb,pigment,face);
        ALBEDO=surface*(1.-.55*face);
        EMISSION=surface*.53*face;
    }
    ROUGHNESS = 1.0;
    SPECULAR = 0.16;
}
"""
    mat.set_shader_parameter("male",role=="male")
    body.material_override = mat

# Shared soft studio illumination in camera space for product and fitting views.
# The garment's vertex colour carries dye, seam and contact shading only.
func fabric_material() -> ShaderMaterial:
    var cloth = ShaderMaterial.new()
    cloth.shader = Shader.new()
    cloth.shader.code = """
shader_type spatial;
render_mode unshaded, cull_disabled;
void fragment() {
    vec3 n = normalize(NORMAL);
    if(n.z < 0.) n = -n;
    float key = dot(n, normalize(vec3(-.52,.74,.85)));
    float fill = dot(n, normalize(vec3(.72,.1,.45)));
    float soft = .50 + .55*smoothstep(-.55,1.,key) + .16*smoothstep(-.35,1.,fill);
    float edge = pow(clamp(1.-n.z,0.,1.),3.);
    vec3 dye = COLOR.rgb;
    ALBEDO = dye * vec3(1.,.987,.972) * soft + (.012+.032*dye)*edge;
}
"""
    return cloth

# Prebuild GLB assets as Godot scenes, keeping the same paths in editor and export builds.
func _initialize() -> void:
    var clothes_only = OS.get_cmdline_user_args().has("--clothes-only")
    var references = OS.get_cmdline_user_args().has("--references-only")
    var menswear = OS.get_cmdline_user_args().has("--menswear-only")
    var catalog = JSON.parse_string(FileAccess.get_file_as_string("res://data/catalog.json"))
    var roles = DirAccess.get_directories_at("res://models")
    for role in roles:
        var folder = "res://models/" + role + "/"
        var destination = "res://assets/" + role + "/"
        DirAccess.make_dir_recursive_absolute(destination)
        for filename in DirAccess.get_files_at(folder):
            if filename.get_extension() != "glb":
                continue
            if references and not filename.begins_with("ref_"):
                continue
            if menswear and (role != "male" or not filename.begins_with("m_")):
                continue
            if clothes_only and filename.get_basename() in ["person","base_top","base_bottom","feet"]:
                continue
            var garment = catalog.items.any(func(item): return role in item.roles and item.model == filename.get_basename())
            if clothes_only and not garment:
                continue
            var doc = GLTFDocument.new()
            var state = GLTFState.new()
            var error = doc.append_from_file(folder + filename, state)
            if error != OK:
                printerr("Cannot import ", filename, " ", error)
                quit(1)
                return
            var root = doc.generate_scene(state)
            if root != null and filename == "person.glb":
                fit_skin(root,role)
            if root != null and garment:
                var meshes = [root] if root is MeshInstance3D else root.find_children("*","MeshInstance3D")
                for mesh in meshes:
                    mesh.material_override = fabric_material()
            var packed = PackedScene.new()
            if root == null or packed.pack(root) != OK or ResourceSaver.save(packed, destination + filename.get_basename() + ".scn", ResourceSaver.FLAG_COMPRESS) != OK:
                printerr("Cannot save ", filename)
                quit(1)
                return
            root.free()
        print("Prepared ", role)
    quit(0)
