#if DEBUG
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using static StudioUI;

public partial class Studio
{
    private async Task CheckStudio()
    {
        try
        {
            OS.LowProcessorUsageMode=false;
            async Task Snapshot(string name)
            {
                while (photos.Busy) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                for(int i=0;i<5;i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if(DisplayServer.GetName()!="headless")
                    GetViewport().GetTexture().GetImage().SavePng("res://.tools/"+name+".png");
            }
            DirAccess.MakeDirRecursiveAbsolute("res://.tools");
            CheckSettings();
            CheckPhotoInput();
            int count = 0;
            void CheckPortraits(string model,int i)
            {
                if(DisplayServer.GetName()=="headless") return;
                string phase=i==0?"":i==1?"-side":"-back";
                using var before=Image.LoadFromFile($"res://.tools/{model}{phase}-top.png");
                using var after=Image.LoadFromFile($"res://.tools/{model}{phase}-chain.png");
                if(before.GetSize()!=after.GetSize()) throw new Exception("Viewport changed during fitting");
                {
                    // Reference head, chin and upper neck, excluding the new collar.
                    var area=room.PortraitHead(i);
                    using var original=before.GetRegion(area);
                    using var wearing=after.GetRegion(area);
                    if(!original.GetData().SequenceEqual(wearing.GetData()))
                        throw new Exception($"Portrait changed during fitting: {model} view {i}");
                }
                GD.Print($"Portrait pixels unchanged: {model}, direction {i}");
            }
            void CheckFront()
            {
                if(room.FixedView!=0 || room.VisibleModels!=1 || !room.ShowReference ||
                    room.RotationAngle!=0 || room.ZoomFactor!=1 || !directions[0].ButtonPressed)
                    throw new Exception("Expected one front-facing model at default zoom");
            }
            void ClickView(int index)
            {
                if(DisplayServer.GetName()=="headless") room.SelectView(index);
                else
                {
                    var b=directions[index];
                    var p=b.GlobalPosition+b.Size/2;
                    GetViewport().PushInput(new InputEventMouseMotion { Position=p,GlobalPosition=p },true);
                    foreach(bool down in new[]{true,false})
                        GetViewport().PushInput(new InputEventMouseButton {
                            Position=p, GlobalPosition=p, ButtonIndex=MouseButton.Left,Pressed=down,
                            ButtonMask=down?MouseButtonMask.Left:0
                        },true);
                }
                if(room.FixedView!=index || room.VisibleModels!=1 || !room.ShowReference ||
                    !directions[index].ButtonPressed || directions.Count(b=>b.ButtonPressed)!=1)
                    throw new Exception($"Direction switch failed {index}, selected {room.FixedView}, visible {room.VisibleModels}, pressed={directions[index].ButtonPressed}");
            }
            void Drag(float dx)
            {
                var pos=room.GlobalPosition+room.Size/2;
                GetViewport().PushInput(new InputEventMouseMotion { Position=pos,GlobalPosition=pos },true);
                GetViewport().PushInput(new InputEventMouseButton {
                    Position=pos,GlobalPosition=pos,ButtonIndex=MouseButton.Left,Pressed=true
                },true);
                var motion=new Vector2(dx,0);
                GetViewport().PushInput(new InputEventMouseMotion {
                    Position=pos+motion,GlobalPosition=pos+motion,Relative=motion,ButtonMask=MouseButtonMask.Left
                },true);
                GetViewport().PushInput(new InputEventMouseButton {
                    Position=pos+motion,GlobalPosition=pos+motion,ButtonIndex=MouseButton.Left,Pressed=false
                },true);
            }
            await Snapshot("initial");
            CheckFront();
            var female=catalog.For("female").ToArray();
            var male=catalog.For("male").ToArray();
            if(female.Intersect(male).Any() || female.Select(p=>p.Model).Intersect(male.Select(p=>p.Model)).Any())
                throw new Exception("Male and female inventory overlap");
            foreach(var item in catalog.Items.Where(p=>p.Slot is "top" or "bottom"))
                if(Catalog.Recommend(item,catalog.Items).SelectMany(l=>l.Pieces)
                    .Any(p=>!p.Roles.SequenceEqual(item.Roles)))
                    throw new Exception("Mixed wardrobe recommendation");
            if(DisplayServer.GetName()!="headless")
            {
                var cardCenter = wardrobe.GlobalPosition + new Vector2(168,225);
                GetViewport().PushInput(new InputEventMouseMotion {
                    Position=cardCenter,GlobalPosition=cardCenter
                },true);
                foreach (bool pressed in new[] { true,false })
                {
                    GetViewport().PushInput(new InputEventMouseButton {
                        Position=cardCenter,GlobalPosition=cardCenter,ButtonIndex=MouseButton.Left,Pressed=pressed
                    },true);
                }
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                while(loading) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if(anchor?.Id!="ivory") throw new Exception("Wardrobe click failed");
                await Snapshot("selected");
                var center = room.GlobalPosition+room.Size/2;
                foreach(bool down in new[]{true,false})
                    GetViewport().PushInput(new InputEventMouseButton {
                        Position=center, GlobalPosition=center, ButtonIndex=MouseButton.WheelUp, Pressed=down
                    },true);
                var startAngle = room.RotationAngle;
                GetViewport().PushInput(new InputEventMouseButton {
                    Position=center, GlobalPosition=center, ButtonIndex=MouseButton.Left, Pressed=true
                },true);
                GetViewport().PushInput(new InputEventMouseMotion {
                    Position=center+new Vector2(120,0), Relative=new Vector2(120,0), ButtonMask=MouseButtonMask.Left
                },true);
                GetViewport().PushInput(new InputEventMouseButton {
                    Position=center, GlobalPosition=center, ButtonIndex=MouseButton.Left, Pressed=false
                },true);
                await Snapshot("camera");
                if(room.ZoomFactor<=1 || room.RotationAngle==startAngle) throw new Exception("Camera input failed");
                room.ResetView();
                OpenSettings();
                await Snapshot("settings");
                CloseDialog();
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            foreach(string target in catalog.Roles)
            {
                await Reset(target);
                CheckFront();
                if(!room.LayersHidden || !room.HasOutfit(target,"person","feet","base_top","base_bottom"))
                    throw new Exception("Default front outfit failed");
                if (role!=target || loading || message.Text!="") throw new Exception("Role preview failed");
                if (DisplayServer.GetName()!="headless")
                {
                    Drag(1);
                    CheckFront();
                    Drag(-80);
                    if(room.ShowReference) throw new Exception("Reference overlay in free view");
                    room.ResetView();
                    ClickView(1);
                    await Snapshot(role+"-side-top");
                    float eighth=Mathf.Min(room.Size.X*.9f,700)/8;
                    Drag(eighth);
                    if(!Mathf.IsEqualApprox(room.RotationAngle,-Mathf.Pi/4) || directions.Any(b=>b.ButtonPressed))
                        throw new Exception("Drag did not start from side");
                    ClickView(2);
                    await Snapshot(role+"-back-top");
                    Drag(-eighth);
                    if(!Mathf.IsEqualApprox(room.RotationAngle,3*Mathf.Pi/4) || directions.Any(b=>b.ButtonPressed))
                        throw new Exception("Drag did not start from back");
                    room.ResetView();
                    room.Zoom(3.6f,0);
                    await Snapshot(role+"-detail");
                    room.Rotate(-Mathf.Pi/4);
                    await Snapshot(role+"-three-quarter");
                    room.Rotate(-Mathf.Pi/2);
                    await Snapshot(role+"-profile");
                    room.ResetView();
                    if(OS.GetCmdlineUserArgs().Contains("--sheets")) await Turnaround();
                }
                foreach(var tab in categories)
                {
                    category=tab;
                    Refresh();
                    await Snapshot(role+"-"+tab);
                }
                category="top";
                var bodyIds=room.BodyIds();
                foreach (var item in catalog.For(role))
                    if (await room.LoadModel(DressingRoom.PathFor(role,item.Model)) == null)
                        throw new Exception("Missing model "+item.Id);
                foreach(var piece in catalog.For(role).Where(p=>p.Slot is "top" or "bottom"))
                {
                    await SelectPiece(piece);
                    if(piece.Position=="outer")
                    {
                        category="top";
                        Refresh();
                        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                        wardrobe.GetChildren().OfType<ScrollContainer>().Single().ScrollVertical=10000;
                        await Snapshot("ref-"+piece.Set);
                        ClickView(1);
                        await Snapshot("ref-side-"+piece.Set);
                        ClickView(2);
                        await Snapshot("ref-back-"+piece.Set);
                        ClickView(0);
                        room.Rotate(-.7f);
                        await Snapshot("ref-angle-"+piece.Set);
                        room.ResetView();
                    }
                    if(piece.Model=="pleated")
                    {
                        if(role!="female" || worn?.Bottom!=piece) throw new Exception("Skirt fit failed");
                        category="bottom";
                        Refresh();
                        var list=wardrobe.GetChildren().OfType<ScrollContainer>().Single();
                        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                        list.ScrollVertical=10000;
                        for(int angle=0;angle<3;angle++)
                        {
                            ClickView(angle);
                            if(!room.MatchesClothing(worn,role) || !bodyIds.SequenceEqual(room.BodyIds()))
                                throw new Exception("Skirt view changed model");
                            await Snapshot("skirt-"+angle);
                        }
                        ClickView(0);
                        room.Rotate(-.75f);
                        await Snapshot("skirt-rotate");
                        room.ResetView();
                        foreach(var candidate in looks)
                        {
                            await Switch(candidate);
                            ClickView(1);
                            await Snapshot("skirt-side-"+candidate.Shoes.Model);
                            ClickView(0);
                        }
                        await Switch(looks[0]);
                        category="top";
                        Refresh();
                    }
                    if(piece.Id is "berry" or "m_oxford")
                    {
                        await Snapshot(role+"-chain");
                        CheckFront();
                        CheckPortraits(role,0);
                        for(int i=1;i<=2;i++)
                        {
                            ClickView(i);
                            if(worn==null || !room.MatchesClothing(worn,role) ||
                                !bodyIds.SequenceEqual(room.BodyIds())) throw new Exception("Lost clothing");
                            await Snapshot(role+(i==1?"-side-chain":"-back-chain"));
                            CheckPortraits(role,i);
                        }
                        ClickView(0);
                        if(DisplayServer.GetName()!="headless")
                        {
                            float step=-Mathf.Min(room.Size.X*.9f,700)/4;
                            Drag(step);
                            await Snapshot(role+"-drag-side");
                            if(!Mathf.IsEqualApprox(room.RotationAngle,-Mathf.Pi/2) || !room.LayersHidden || room.VisibleModels!=1)
                                throw new Exception("Side drag failed");
                            Drag(step);
                            await Snapshot(role+"-drag-back");
                            if(!Mathf.IsEqualApprox(Mathf.Abs(room.RotationAngle),Mathf.Pi))
                                throw new Exception("Back drag failed");
                            Drag(-step);
                            if(!Mathf.IsEqualApprox(room.RotationAngle,-Mathf.Pi/2))
                                throw new Exception("Reverse drag failed");
                            await Switch(looks[^1]);
                            if(!Mathf.IsEqualApprox(room.RotationAngle,-Mathf.Pi/2) ||
                                !bodyIds.SequenceEqual(room.BodyIds()) || worn!=looks[^1])
                                throw new Exception("Drag angle lost during clothing change");
                            await Switch(looks[0]);
                            room.ResetView();
                            CheckFront();
                            if(!room.MatchesClothing(worn,role)) throw new Exception("Lost outfit on reset");
                        }
                    }
                    if(piece.Id=="navy") await Snapshot(role+"-stripe");
                    if(piece.Id=="sand") await Snapshot(role+"-wide");
                    if(role=="male") await Snapshot(piece.Id);
                    if (looks.Count is <1 or >3 || worn!=looks[0] || looks.Any(l=>!l.Pieces.Contains(piece)))
                        throw new Exception("Invalid recommendation "+piece.Name);
                    foreach(var look in looks.ToArray())
                    {
                        await Switch(look);
                        if(look.Pieces.Any(p=>!catalog.For(role).Contains(p)))
                            throw new Exception("Recommendation outside the active wardrobe");
                        if(!room.MatchesClothing(look,role) || !bodyIds.SequenceEqual(room.BodyIds()) ||
                            !room.HasOutfit(role,look.Pieces.Select(p=>p.Model).Prepend("person").ToArray()))
                            throw new Exception($"Unexpected clothing: {role}/{piece.Id}/{look.Scene} ref={room.ShowReference} layers={room.MatchesClothing(look,role)} same={bodyIds.SequenceEqual(room.BodyIds())} loaded={worn==look}");
                        if (worn!=look) throw new Exception("Outfit did not load");
                        count++;
                        if(piece.Id=="sage" && look.Extra?.Id=="bag") await Snapshot(role+"-bag");
                    }
                    if (piece.Id=="berry") await Snapshot(role);
                }
                var inventory=catalog.For(role).ToArray();
                var tops=inventory.Where(p=>p.Slot=="top").ToArray();
                var bottoms=inventory.Where(p=>p.Slot=="bottom").ToArray();
                var shoes=inventory.Where(p=>p.Slot=="shoes").ToArray();
                if(DisplayServer.GetName()!="headless")
                {
                    ClickView(2);
                    await SelectPiece(tops[3]);
                    if (room.FixedView!=2 || !bodyIds.SequenceEqual(room.BodyIds()) ||
                        room.RotationAngle!=Mathf.Pi) throw new Exception("Free view moved during fitting");
                    await Snapshot(role+"-worn-back");
                    room.ResetView();
                }
                if(tops.Length<4 || bottoms.Length<4 || shoes.Length<3 || inventory.Count(p=>p.Slot=="extra")<3)
                    throw new Exception("Insufficient inventory for "+role);
                for(int limit=1;limit<=2;limit++)
                {
                    var subset=inventory.Where(p=>p.Slot!="bottom").Concat(bottoms.Take(limit)).ToArray();
                    if(Catalog.Recommend(tops[0],subset).Count!=limit) throw new Exception("Insufficient results");
                }
                var added=tops[0] with { Id="temporary_new_item" };
                var extended=inventory.Append(added).ToArray();
                if(!Catalog.Recommend(added,extended).Any(l=>l.Top==added)) throw new Exception("Catalog expansion failed");
                var withoutShoes=inventory.Where(p=>p.Slot!="shoes").ToArray();
                if (Catalog.Recommend(tops[0],withoutShoes).Count!=0)
                    throw new Exception("Incomplete outfit");
                var withoutExtras=inventory.Where(p=>p.Slot!="extra").ToArray();
                if (!Catalog.Recommend(tops[0],withoutExtras).Any(l=>l.Extra==null))
                    throw new Exception("Optional accessory failed");
                if (await room.Wear(role,new Look("通勤",tops[0] with { Model="missing" },bottoms[0],shoes[0],null)))
                    throw new Exception("Invalid mesh loaded");
                await Task.WhenAll(SelectPiece(tops[0]),SelectPiece(tops[1]));
                if (anchor!=tops[1]) throw new Exception("Stale selection");
                await Reset(role);
                CheckFront();
                if(!room.HasOutfit(role,"person","feet","base_top","base_bottom"))
                    throw new Exception("Default outfit restoration failed");
                if (anchor!=null || worn!=null || looks.Count!=0) throw new Exception("Reset failed");
            }
            foreach(var target in new[]{"female","male","female"})
            {
                if(DisplayServer.GetName()=="headless") await Reset(target);
                else
                {
                    var button=roles.GetChildren().OfType<Button>().ElementAt(target=="male"?1:0);
                    var center=button.GlobalPosition+button.Size/2;
                    GetViewport().PushInput(new InputEventMouseMotion { Position=center,GlobalPosition=center },true);
                    foreach(bool down in new[]{true,false})
                        GetViewport().PushInput(new InputEventMouseButton {
                            Position=center,GlobalPosition=center,ButtonIndex=MouseButton.Left,Pressed=down,
                            ButtonMask=down?MouseButtonMask.Left:0
                        },true);
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    while(loading) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                if(role!=target || category!="top" || anchor!=null || worn!=null || looks.Count!=0 ||
                    !room.LayersHidden || !room.HasOutfit(role,"person","feet","base_top","base_bottom"))
                    throw new Exception("Previous wardrobe survived role switch");
                var owned=target=="male"?male:female;
                var foreign=target=="male"?female:male;
                var labels=wardrobe.FindChildren("*","Label",true,false).OfType<Label>().Select(l=>l.Text).ToArray();
                if(owned.Where(p=>p.Slot=="top").Any(p=>!labels.Contains(p.Name)) ||
                    foreign.Any(p=>labels.Contains(p.Name)))
                    throw new Exception("Wardrobe cards did not switch with the model");
                await SelectPiece(owned.First(p=>p.Slot=="top"));
                var wrong=Catalog.Recommend(foreign.First(p=>p.Slot=="top"),foreign)[0];
                if(worn==null || await room.Wear(target,wrong) || !room.MatchesClothing(worn,target) ||
                   worn.Pieces.Any(p=>!owned.Contains(p))) throw new Exception("Wrong role on try-on");
            }
            await Reset(role);
            await CheckSavedLooks(Snapshot);
            GD.Print($"Separate wardrobes OK: female={female.Length}, male={male.Length}");
            GD.Print($"Outfits tested: {count}");
            if(OS.GetCmdlineUserArgs().Contains("--benchmark-studio")) await Benchmark();
            if(OS.GetCmdlineUserArgs().Contains("--endurance")) await Endurance();
            GD.Print("STUDIO_CHECK_OK");
            GetTree().Quit();
        }
        catch(Exception ex)
        {
            GD.PrintErr(ex.ToString());
            GetTree().Quit(1);
        }
    }

    private static void CheckPhotoInput()
    {
        using var photo=WardrobePhoto.Read(ProjectSettings.GlobalizePath("res://previews/female/knit.webp"));
        using var original=photo.GetRegion(new Rect2I(0,0,240,360));
        var bytes=original.SavePngToBuffer();
        using var png=WardrobePhoto.Decode(bytes);
        if(png.GetSize()!=original.GetSize()) throw new Exception("PNG size mismatch");
        bytes[16]=127;
        try { using var huge=WardrobePhoto.Decode(bytes); throw new Exception("Unsafe PNG accepted"); }
        catch(System.IO.InvalidDataException) { }
        try { using var broken=WardrobePhoto.Decode(new byte[80]); throw new Exception("Invalid photo accepted"); }
        catch(System.IO.InvalidDataException) { }
        var jpeg=original.SaveJpgToBuffer();
        byte[] exif=[255,225,0,34,69,120,105,102,0,0,73,73,42,0,8,0,0,0,1,0,18,1,3,0,1,0,0,0,6,0,0,0,0,0,0,0];
        using var rotated=WardrobePhoto.Decode([..jpeg[..2],..exif,..jpeg[2..]]);
        if(rotated.GetSize()!=new Vector2I(360,240)) throw new Exception("JPEG rotation failed");
        GD.Print("Photo input bounds, WebP, PNG, JPEG and EXIF rotation OK");
    }

    private async Task CheckSavedLooks(Func<string,Task> snapshot)
    {
        var original=closet;
        var folder=System.IO.Directory.CreateTempSubdirectory("FittingStudioLooks-");
        try
        {
            closet=new PersonalCloset(folder.FullName);
            closet.Load();
            foreach(string target in catalog.Roles)
            {
                await Reset(target);
                var pieces=catalog.For(role).ToArray();
                await SelectPiece(pieces.First(p=>p.Slot=="top"));
                var first=worn!;
                int count=closet.Outfits.Count;
                SaveLookDialog();
                CloseDialog();
                if(closet.Outfits.Count!=count) throw new Exception("Saved without confirmation");
                SaveLookDialog();
                modal!.FindChildren("*","Button",true,false).OfType<Button>().Single(b=>b.Text=="保存")
                    .EmitSignal(BaseButton.SignalName.Pressed);
                if(closet.Outfits.Count!=count+1) throw new Exception("Recommended outfit not saved");
                ToggleManual();
                foreach(string slot in categories)
                {
                    var old=worn!;
                    var next=pieces.First(p=>p.Slot==slot && !old.Pieces.Contains(p));
                    await ReplacePiece(next);
                    if(!worn!.Pieces.Contains(next) ||
                        !old.Pieces.Where(p=>p.Slot!=slot).SequenceEqual(worn.Pieces.Where(p=>p.Slot!=slot)))
                        throw new Exception("Manual swap affected another slot");
                }
                await snapshot("custom-"+role);
                var custom=worn!;
                if(closet.Outfits.Count!=count+1) throw new Exception("Autosaved outfit");
                closet.SaveOutfit(role,"我的搭配",custom);
                closet=new PersonalCloset(folder.FullName);
                closet.Load();
                var mine=closet.Outfits.Where(s=>s.Role==role).ToArray();
                if(mine.Length!=2 || mine[0].Resolve(catalog)!=custom || mine[1].Resolve(catalog)!=first)
                    throw new Exception("Saved outfit mismatch");
                await Reset(role);
                MyOutfits();
                await snapshot("saved-"+role);
                var row=modal!.FindChildren("*","Button",true,false).OfType<Button>().First(b=>b.Text=="");
                row.EmitSignal(BaseButton.SignalName.Pressed);
                while(loading) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if(worn!=custom || !manual) throw new Exception("Rewear failed");
                closet.RemoveOutfit(mine[0]);
                closet.Load();
                if(closet.Outfits.Count!=count+1) throw new Exception("Remove saved outfit failed");
            }
            foreach(int set in new[]{1,2,3})
            {
                await Reset(set==3?"female":"male");
                var parts=catalog.For(role).Where(p=>p.Set==set).ToArray();
                if(parts.Length!=(set==1?8:6)) throw new Exception("Reference item count");
                await SelectPiece(parts[0]);
                var full=worn!;
                foreach(var part in parts)
                    if(!full.Pieces.Contains(part) || Catalog.Recommend(part,catalog.Items).Single()!=full)
                        throw new Exception("Missing reference item "+part.Id);
                ToggleManual();
                await snapshot("ref-manual-"+set);
                closet.SaveOutfit(role,"原图搭配"+set,full);
                closet=new PersonalCloset(folder.FullName);
                closet.Load();
                var loaded=closet.Outfits[0].Resolve(catalog);
                if(loaded!=full) throw new Exception("Layered save mismatch");
                foreach(var part in parts.Where(p=>p.Position=="outer" || p.Slot=="extra"))
                {
                    await Switch(full.Change(part.Position,null));
                    if(worn!.Pieces.Contains(part) || worn.Pieces.Count()!=parts.Length-1)
                        throw new Exception("Removing one layer affected others");
                    if(part.Position=="outer") await snapshot("ref-inner-"+set);
                    await ReplacePiece(part);
                    if(!worn!.Pieces.SequenceEqual(full.Pieces)) throw new Exception("Layer swap failed");
                }
                if(set==1)
                {
                    foreach(string position in new[]{"hat","wrist","top","outer"})
                        await ReplacePiece(catalog.For(role).Single(p=>p.Set==2 && p.Position==position));
                    var mixed=worn!;
                    if(mixed.Pieces.Count()!=10 || mixed.Top.Set!=2 || mixed.Outer?.Set!=2 ||
                       mixed.Bag!=full.Bag || mixed.Chest!=full.Chest || mixed.Socks!=full.Socks)
                        throw new Exception("Mixed set lost a slot");
                    await snapshot("ref-mixed");
                    closet.SaveOutfit(role,"混搭",mixed);
                    closet=new PersonalCloset(folder.FullName);
                    closet.Load();
                    if(closet.Outfits[0].Resolve(catalog)!=mixed) throw new Exception("Mixed set lost on reload");
                }
                await Reset(role);
                await Switch(loaded);
                if(worn!=full || !room.MatchesClothing(full,role)) throw new Exception("Reference rewear failed");
                GD.Print($"Reference {set} restored: {parts.Length} items");
            }
            await Reset("female");
            GD.Print("Manual swaps, explicit saves and rewear OK");
        }
        finally
        {
            closet=original;
            System.IO.File.Delete(System.IO.Path.Combine(folder.FullName,"outfits-v1.json"));
            if(folder.GetFileSystemInfos().Length==0) folder.Delete();
        }
    }

    private async Task Turnaround()
    {
        var sheet=Put(this,new SubViewport {
            Size=new Vector2I(1920,1360), RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled
        });
        var page=Place(sheet,new ColorRect { Theme=Theme,Color=((ColorRect)backdrop).Color },0,0,1920,1360);
        var model=new DressingRoom { UseReferenceCards=false };
        for(int i=0;i<3;i++)
        {
            Place(page,new TextureRect {
                Texture=shadow.Texture,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize
            },i*640+140,1268,360,50);
        }
        Place(page,model,0,90,1920,1240);
        model.Quality(false);
        if(!await model.Wear(role,null)) throw new Exception("Turnaround failed");
        sheet.RenderTargetUpdateMode=SubViewport.UpdateMode.Always;
        for(int j=0;j<5;j++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        using var shot=sheet.GetTexture().GetImage();
        if(shot.SavePng($"res://.tools/{role}-views.png")!=Error.Ok) throw new Exception("Snapshot failed");
        sheet.QueueFree();
    }

    private static void CheckSettings()
    {
        var folder=System.IO.Directory.CreateTempSubdirectory("FittingStudioCheck-");
        StudioData.TestDirectory=folder.FullName;
        string PathOf(string name)=>System.IO.Path.Combine(folder.FullName,name);
        try
        {
            var baseline=new StudioData(Low:true);
            baseline.Save();
            new StudioData().Save();
            System.IO.File.WriteAllText(PathOf("settings.json"),"{");
            if(StudioData.Read(out bool recovered)!=baseline || !recovered)
                throw new Exception("Settings backup recovery failed");
            baseline.Save();
            StudioData.Log("OUTFIT_LOAD");
            StudioData.Log("UNAPPROVED_FIELD");
            StudioData.Export(PathOf("export.log"));
            var lines=System.IO.File.ReadAllLines(PathOf("export.log"));
            if(lines.Length!=1 || !lines[0].EndsWith("|OUTFIT_LOAD"))
                throw new Exception("Diagnostics allowlist failed");
            StudioData.Clear();
            if(folder.GetFiles().Length!=1 || !System.IO.File.Exists(PathOf("export.log")))
                throw new Exception("Local cleanup failed");
        }
        finally
        {
            StudioData.TestDirectory=null;
            System.IO.File.Delete(PathOf("export.log"));
            if(folder.GetFiles().Length==0) folder.Delete();
        }
    }

    private async Task Endurance()
    {
        var watch=System.Diagnostics.Stopwatch.StartNew();
        using var process=System.Diagnostics.Process.GetCurrentProcess();
        int cycles=0;
        var readings=new System.Collections.Generic.List<long>();
        while(watch.Elapsed.TotalMinutes<30)
        {
            foreach (var target in catalog.Roles)
            {
                await Reset(target);
                foreach (var piece in catalog.For(role).Where(p=>p.Slot is "top" or "bottom"))
                {
                    await SelectPiece(piece);
                    if(anchor!=piece || worn==null) throw new Exception("Endurance selection failed");
                    await Switch(looks[^1]);
                    if(worn!=looks[^1]) throw new Exception("Endurance preview failed");
                    await ToSignal(GetTree().CreateTimer(.4),SceneTreeTimer.SignalName.Timeout);
                }
            }
            process.Refresh();
            readings.Add(process.WorkingSet64);
            GD.Print($"Cycle {++cycles} / {watch.Elapsed.TotalMinutes:F1} min, working set {process.WorkingSet64/1048576} MiB");
        }
        GD.Print($"Endurance completed: peak {process.PeakWorkingSet64/1048576} MiB");
        System.IO.File.WriteAllText(ProjectSettings.GlobalizePath("res://.tools/endurance.json"),
            System.Text.Json.JsonSerializer.Serialize(readings));
    }

    private async Task Benchmark()
    {
        room.Quality(true);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var samples = new System.Collections.Generic.List<double>();
        var frames = new System.Collections.Generic.List<double>();
        var loadingTimes = new System.Collections.Generic.List<double>();
        double P95(System.Collections.Generic.List<double> values) =>
            values.Order().ElementAt((int)Math.Ceiling(values.Count*.95)-1);
        var inventory=catalog.For(role).ToArray();
        for (int i=0;i<40;i++)
        {
            var piece=inventory[i%8];
            double started=clock.Elapsed.TotalMilliseconds;
            Catalog.Recommend(piece,inventory);
            samples.Add(clock.Elapsed.TotalMilliseconds-started);
            started=clock.Elapsed.TotalMilliseconds;
            await SelectPiece(piece);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            loadingTimes.Add(clock.Elapsed.TotalMilliseconds-started);
        }
        var timer = System.Diagnostics.Stopwatch.StartNew();
        double previous=0;
        while (timer.Elapsed.TotalSeconds<60)
        {
            double seconds=timer.Elapsed.TotalSeconds;
            room.Rotate((float)seconds);
            room.Zoom((1.32f+.31f*Mathf.Sin((float)seconds))/room.ZoomFactor);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            double now=timer.Elapsed.TotalMilliseconds;
            frames.Add(now-previous);
            previous=now;
        }
        GD.Print($"P95 ms: rules={P95(samples):F2}, outfit={P95(loadingTimes):F2}, frame={P95(frames):F2}, samples={frames.Count}, peak working set MiB={System.Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64/1048576}");
        System.IO.File.WriteAllText(ProjectSettings.GlobalizePath("res://.tools/measurements.json"),
            System.Text.Json.JsonSerializer.Serialize(new { samples,frames,loadingTimes }));
    }
}
#endif
