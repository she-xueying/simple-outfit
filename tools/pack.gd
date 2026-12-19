extends SceneTree

func _initialize() -> void:
    var output = "res://build/"
    DirAccess.make_dir_recursive_absolute(output)
    var packer = PCKPacker.new()
    assert(packer.pck_start(output + "FittingStudio.pck") == OK)
    var cfg = output + ".settings.cfg"
    var settings = FileAccess.open(cfg, FileAccess.WRITE)
    settings.store_string('_custom_features="dotnet"\n' + FileAccess.get_file_as_string("res://project.godot"))
    settings.close()
    assert(packer.add_file("res://project.godot", cfg) == OK)
    var cache = FileAccess.open(output+".global.cfg", FileAccess.WRITE)
    cache.store_string("list=[]\n")
    cache.close()
    assert(packer.add_file("res://.godot/global_script_class_cache.cfg", output+".global.cfg") == OK)
    var stub = FileAccess.open(output+".stub", FileAccess.WRITE)
    stub.store_string("\n")
    stub.close()
    assert(packer.add_file("res://Studio.cs", output+".stub") == OK)
    var paths = ["Studio.tscn", "data/catalog.json"]
    var catalog = JSON.parse_string(FileAccess.get_file_as_string("res://data/catalog.json"))
    for role in catalog.roles:
        paths.append("data/reference/"+role+".png")
        var folder = "assets/"+role+"/"
        for base in ["person", "feet", "base_top", "base_bottom"]:
            paths.append(folder+base+".scn")
        for item in catalog.items:
            if role in item.roles and not paths.has(folder+item.model+".scn"):
                paths.append(folder+item.model+".scn")
                paths.append("previews/"+role+"/"+item.get("art",item.model+".webp"))
    for path in paths:
        assert(packer.add_file("res://"+path,"res://"+path) == OK)
    assert(packer.flush() == OK)
    for filename in [cfg,output+".global.cfg",output+".stub"]:
        DirAccess.remove_absolute(filename)
    print("Packed ", paths.size(), " scene and data files")
    quit()
