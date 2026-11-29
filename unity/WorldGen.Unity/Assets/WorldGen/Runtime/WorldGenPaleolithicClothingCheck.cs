using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using WorldGen.Core;

public sealed partial class LocalTerrainExplorer
{
    IEnumerator CheckPaleolithicClothingFlow(string output,List<string> report)
    {
        void Check(bool ok,string text){if(!ok)throw new InvalidOperationException(text);report.Add("PASS "+text);Debug.Log("CLOTHING CHECK PASS "+text);}
        IEnumerator Shot(string name)
        {
            // Hidden/batch windows cannot supply a valid screen backbuffer.
            // Read the actual native portrait camera target after rendering it.
            yield return null;inventoryPreviewCamera.Render();var previous=RenderTexture.active;var capture=new Texture2D(inventoryPortrait.width,inventoryPortrait.height,TextureFormat.RGB24,false);
            try{RenderTexture.active=inventoryPortrait;capture.ReadPixels(new Rect(0,0,inventoryPortrait.width,inventoryPortrait.height),0,0);capture.Apply();}
            finally{RenderTexture.active=previous;}
            var pixels=capture.GetPixels32();bool visible=pixels.Any(p=>p.r>45||p.g>45||p.b>45);
            Check(visible,"Native camera image contains rendered content: "+name);File.WriteAllBytes(Path.Combine(output,name+".png"),capture.EncodeToPNG());Destroy(capture);
        }
        void CheckCoverage(Possession item,bool feet,bool legs=false)
        {
            var root=inventoryPreviewGear.First(g=>portableRoots.TryGetValue(g,out var p)&&p==item);var visual=garmentVisuals[root];var native=HumanNativeMesh(visual.Source.sharedMesh);var fit=new GarmentPattern(native,visual.Source,inventoryPreviewActor.Root.transform);
            var bodyMesh=new Mesh();var clothMesh=new Mesh();visual.Source.BakeMesh(bodyMesh);visual.Skin.BakeMesh(clothMesh);var points=bodyMesh.vertices;var normals=bodyMesh.normals;
            var probe=new GameObject("Native fitted garment coverage probe");probe.transform.SetParent(visual.Skin.transform,false);var collider=probe.AddComponent<MeshCollider>();collider.sharedMesh=clothMesh;bool priorBackfaces=Physics.queriesHitBackfaces;
            try
            {
                // Garments render both sides, so the CPU query uses the same
                // two-sided physical surface for these few native skin points.
                Physics.queriesHitBackfaces=true;Physics.SyncTransforms();int tested=0;
                foreach(string side in new[]{"l","r"})
                {
                    float shoulderX=Mathf.Abs(fit.Bone("upperarm_"+side).x),shoulderY=fit.Bone("upperarm_"+side).y,footY=fit.Bone("foot_"+side).y,kneeY=fit.Bone("calf_"+side).y,thighY=fit.Bone("thigh_"+side).y;
                    var candidates=Enumerable.Range(0,fit.Body.Length).Where(i=>legs?
                        (fit.Dominant[i]=="thigh_"+side||fit.Dominant[i]=="calf_"+side)&&fit.Body[i].y>footY+fit.Height*.035f&&fit.Body[i].y<thighY-fit.Height*.025f:feet?
                        (fit.Dominant[i]=="foot_"+side||fit.Dominant[i]=="ball_"+side||fit.Dominant[i].StartsWith("toe")&&fit.Dominant[i].EndsWith("_"+side))&&fit.Body[i].y<footY+fit.Height*.025f:
                        (fit.Dominant[i]=="clavicle_"+side||fit.Dominant[i]=="upperarm_"+side)&&Mathf.Abs(fit.Body[i].x)>fit.Height*.075f&&Mathf.Abs(fit.Body[i].x)<shoulderX+fit.Height*.025f&&fit.Body[i].y>shoulderY-fit.Height*.025f).ToArray();
                    string label=legs?"knee/calf":feet?"foot":"shoulder";Check(candidates.Length>0,"The native body supplies actual "+label+" coverage landmarks: "+side);
                    var groups=legs?new[]{candidates.Where(i=>Mathf.Abs(fit.Body[i].y-kneeY)<fit.Height*.025f).ToArray(),candidates.Where(i=>Mathf.Abs(fit.Body[i].y-(kneeY+footY)*.5f)<fit.Height*.03f).ToArray()}:new[]{candidates};
                    foreach(var sample in groups)
                    {
                        Check(sample.Length>0,"Actual native "+label+" sample is present: "+side);
                        var landmarks=new[]{sample.OrderBy(i=>fit.Body[i].x).First(),sample.OrderByDescending(i=>fit.Body[i].x).First(),sample.OrderBy(i=>fit.Body[i].z).First(),sample.OrderByDescending(i=>fit.Body[i].z).First(),sample.OrderByDescending(i=>fit.Body[i].y).First()}.Distinct();
                        foreach(int index in landmarks)
                        {
                            Vector3 point=visual.Source.transform.TransformPoint(points[index]),normal=visual.Source.transform.TransformDirection(normals[index]).normalized;
                            Check(collider.Raycast(new Ray(point+normal*.06f,-normal),out _, .061f),"Actual posed skin landmark remains inside fitted "+item.Kind+" ("+side+", vertex "+index+")");tested++;
                        }
                    }
                }
                Check(tested>=(legs?12:6),"Coverage uses both native "+(legs?"knees and calves":feet?"feet":"shoulders")+" in the current rendered pose");
            }
            finally{Physics.queriesHitBackfaces=priorBackfaces;collider.enabled=false;Destroy(probe);Destroy(bodyMesh);Destroy(clothMesh);}
        }
        void RecordModel(string role,HumanActor actor)
        {
            var body=GarmentBody(actor.Root.transform);var native=HumanNativeMesh(body.sharedMesh);
            string info="role="+role+"; variant="+actor.Definition.Variant+"; prefab="+(actor.AgeModel?.Prefab??actor.Definition.Prefab).name+"; mesh="+native.name+"; vertices="+native.vertexCount+"; rootScale="+actor.Root.transform.localScale.ToString("F6")+"; eyeHeight="+actor.Definition.EyeHeight+"; inherited="+(actor.Phenotype!=null);
            File.WriteAllText(Path.Combine(output,"clothes-model-"+role+".txt"),info+(actor.Phenotype==null?"":"\nphenotype="+JsonUtility.ToJson(actor.Phenotype)));report.Add("FIXTURE "+info);Debug.Log("CLOTHING MODEL "+info);
        }
        void CheckBootOverlap(Possession boot,Possession trousers)
        {
            var bootRoot=inventoryPreviewGear.First(g=>portableRoots.TryGetValue(g,out var p)&&p==boot);var pantRoot=inventoryPreviewGear.First(g=>portableRoots.TryGetValue(g,out var p)&&p==trousers);
            var shoes=garmentVisuals[bootRoot];var pants=garmentVisuals[pantRoot];var fit=new GarmentPattern(HumanNativeMesh(shoes.Source.sharedMesh),shoes.Source,inventoryPreviewActor.Root.transform);
            var raw=shoes.Skin.sharedMesh.vertices.Select(v=>new Vector3(Vector3.Dot(v,fit.Right),Vector3.Dot(v,fit.Up),Vector3.Dot(v,fit.Forward))).ToArray();var shoePose=new Mesh();var pantPose=new Mesh();shoes.Skin.BakeMesh(shoePose);pants.Skin.BakeMesh(pantPose);var points=shoePose.vertices;
            var probe=new GameObject("Actual boot and trouser overlap");probe.transform.SetParent(pants.Skin.transform,false);var collider=probe.AddComponent<MeshCollider>();collider.sharedMesh=pantPose;bool prior=Physics.queriesHitBackfaces;
            try
            {
                Physics.queriesHitBackfaces=true;Physics.SyncTransforms();
                foreach(string side in new[]{"l","r"})
                {
                    float sign=Mathf.Sign(fit.Bone("foot_"+side).x),top=fit.Bone("foot_"+side).y+fit.Height*.105f;var candidates=Enumerable.Range(0,raw.Length).Where(i=>raw[i].x*sign>0&&raw[i].y>top-fit.Height*.02f).ToArray();
                    Check(candidates.Length>0,"Actual fitted boot cuff is present beneath trousers: "+side);
                    var selected=new[]{candidates.OrderBy(i=>raw[i].x).First(),candidates.OrderByDescending(i=>raw[i].x).First(),candidates.OrderBy(i=>raw[i].z).First(),candidates.OrderByDescending(i=>raw[i].z).First()}.Distinct();
                    var foot=shoes.Source.bones.First(b=>b!=null&&b.name=="foot_"+side).position;var knee=shoes.Source.bones.First(b=>b!=null&&b.name=="calf_"+side).position;var axis=(knee-foot).normalized;
                    foreach(int i in selected){var point=shoes.Skin.transform.TransformPoint(points[i]);var normal=(point-(foot+axis*Vector3.Dot(point-foot,axis))).normalized;Check(collider.Raycast(new Ray(point+normal*.06f,-normal),out _,.061f),"The rendered boot cuff stays inside the moving trouser layer: "+side+" vertex "+i);}
                }
            }
            finally{Physics.queriesHitBackfaces=prior;collider.enabled=false;Destroy(probe);Destroy(shoePose);Destroy(pantPose);}
        }
        InitializeInventory();SetInventoryOpen(true);yield return null;
        var garments=new List<Possession>();
        foreach(var kind in new[]{PossessionKind.FurCoat,PossessionKind.HideLeggings,PossessionKind.HideFootwear,PossessionKind.HideHood})
        {
            var item=PortableTechnology.Create(kind,Position,"deer",1);Inventory.Items.Add(item);garments.Add(item);
            Check(MovePossession(item.Id,PortableTechnology.Wear(item).Value),"Wear actual garment: "+kind);
        }
        var pack=PortableTechnology.Create(PossessionKind.HidePack,Position,"deer",1);Inventory.Items.Add(pack);Check(MovePossession(pack.Id,PossessionPlace.Back),"Pack remains independent of clothing");
        UpdateInventoryVisuals();double until=Time.unscaledTimeAsDouble+30;
        while((inventoryPreviewActor==null||!animalModels.ContainsKey("deer"))&&Time.unscaledTimeAsDouble<until)yield return null;
        Check(inventoryPreviewActor!=null,"Actual native inventory actor exists");RecordModel("player",inventoryPreviewActor);
        Check(animalModels.TryGetValue("deer",out var coatSource)&&coatSource.Asset.Coats!=null,"The actual deer source coat is resident even when wildlife actors are disabled");
        UpdatePortableAppearances();
        // One representative equipped scene is emitted first, so the owner can
        // judge actual fit before the remaining outfit views are produced.
        var faceState=inventoryPreviewActor.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r=>GarmentBeard(r.name)||r.name.IndexOf("eyebrow",StringComparison.OrdinalIgnoreCase)>=0).ToDictionary(r=>r,r=>r.enabled);
        var helmet=PortableTechnology.Create(PossessionKind.MetalHelmet,Position);var shield=PortableTechnology.Create(PossessionKind.WoodenShield,Position);var earlyMail=PortableTechnology.Create(PossessionKind.MailShirt,Position);
        foreach(var item in new[]{helmet,shield,earlyMail})Inventory.Items.Add(item);
        Check(MovePossession(garments[3].Id,PossessionPlace.Ground)&&MovePossession(garments[0].Id,PossessionPlace.Ground),"Clear actual head and torso attachments for the armor review");
        Check(MovePossession(helmet.Id,PossessionPlace.Head)&&MovePossession(earlyMail.Id,PossessionPlace.Torso)&&MovePossession(shield.Id,PossessionPlace.LeftHand),"Equip actual helmet, mail and shield possessions");UpdateInventoryVisuals();
        inventoryPreviewYaw=180;RenderInventoryPreview();yield return Shot("clothes-00-equipped-full");
        CheckCoverage(earlyMail,false);CheckCoverage(garments[2],true);CheckCoverage(garments[1],false,true);
        var scalp=inventoryPreviewActor.Root.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r=>GarmentHair(r.name)&&!GarmentBeard(r.name)).ToArray();
        Check(scalp.Length>0&&scalp.All(r=>!r.enabled),"The actual native scalp hairstyle is covered by the worn helmet");
        Check(faceState.All(p=>p.Key==null||p.Key.enabled==p.Value),"Helmet preserves the original beard and eyebrow visibility");
        var previewShield=inventoryPreviewGear.First(g=>portableRoots.TryGetValue(g,out var item)&&item==shield);var previewHelmet=inventoryPreviewGear.First(g=>portableRoots.TryGetValue(g,out var item)&&item==helmet);
        var previewBones=inventoryPreviewActor.Root.GetComponentsInChildren<Transform>(true).GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First());
        Check(Vector3.Distance(previewShield.transform.TransformPoint(new Vector3(0,.5f,-.38f)),previewBones["hand_l"].position)<.015f,"The actual shield rear grip meets the native left palm");
        var helmetMesh=previewHelmet.GetComponentInChildren<MeshFilter>().sharedMesh;var shieldMesh=previewShield.GetComponentInChildren<MeshFilter>().sharedMesh;
        Check(helmetMesh.bounds.size.y*(float)helmet.HeightM>.14f&&helmetMesh.bounds.size.y*(float)helmet.HeightM<.32f&&shieldMesh.bounds.size.z*(float)shield.DepthM>.05f,"Native helmet is head-sized and shield has real boss/grip depth");
        float armorHeight=HumanActualEye(inventoryPreviewActor)+.13f*inventoryPreviewActor.Root.transform.localScale.y;
        inventoryPreviewCamera.transform.localPosition=new Vector3(0,armorHeight*.91f,-armorHeight*.7f);inventoryPreviewCamera.transform.LookAt(inventoryPreviewRoot.transform.position+Vector3.up*armorHeight*.87f);yield return Shot("clothes-01-helmet-front-close");
        inventoryPreviewYaw=90;RenderInventoryPreview();inventoryPreviewCamera.transform.localPosition=new Vector3(0,armorHeight*.78f,-armorHeight*.9f);inventoryPreviewCamera.transform.LookAt(inventoryPreviewRoot.transform.position+Vector3.up*armorHeight*.71f);yield return Shot("clothes-02-helmet-shield-side-close");
        for(int frame=0;frame<18;frame++)AnimateHuman(inventoryPreviewActor,2.5f,false,false,1f/30);inventoryPreviewYaw=145;RenderInventoryPreview();yield return Shot("clothes-03-equipped-walking");
        CheckCoverage(earlyMail,false);CheckCoverage(garments[2],true);CheckCoverage(garments[1],false,true);
        previewShield=inventoryPreviewGear.First(g=>portableRoots.TryGetValue(g,out var item)&&item==shield);Check(Vector3.Distance(previewShield.transform.TransformPoint(new Vector3(0,.5f,-.38f)),previewBones["hand_l"].position)<.015f,"Walking pose preserves native shield grip attachment");
        Check(MovePossession(helmet.Id,PossessionPlace.Ground)&&MovePossession(earlyMail.Id,PossessionPlace.Ground)&&MovePossession(shield.Id,PossessionPlace.Ground),"Remove reviewed armor without losing the actual items");
        Check(MovePossession(garments[3].Id,PossessionPlace.Head)&&MovePossession(garments[0].Id,PossessionPlace.Torso),"Restore winter clothing for fitted garment lifecycle checks");UpdateInventoryVisuals();
        UpdatePortableAppearances();inventoryPreviewYaw=180;RenderInventoryPreview();yield return Shot("clothes-front");
        inventoryPreviewYaw=0;RenderInventoryPreview();yield return Shot("clothes-back");
        foreach(var item in garments)
        {
            var root=inventoryVisuals[item.Id];Check(garmentVisuals.TryGetValue(root,out var visual)&&visual.Skin.sharedMesh.vertexCount>0,"Garment uses the actor's skin weights: "+item.Kind);
            Check(visual.Skin.bones.Length==visual.Source.bones.Length&&visual.Skin.sharedMesh.bindposes.Length==visual.Source.sharedMesh.bindposes.Length,"Skin bind poses are retained: "+item.Kind);
            Check(visual.Folded.All(r=>!r.enabled),"Folded object is hidden while worn: "+item.Kind);
        }
        var markedItem=garments[0];var markedRoot=inventoryVisuals[markedItem.Id];var markedSkin=garmentVisuals[markedRoot].Skin;var markProps=new MaterialPropertyBlock();
        markedItem.PigmentMarked=true;markedItem.PigmentColour=new V(.7,.15,.03);RefreshPortableRoot(markedRoot,markedItem);markedSkin.GetPropertyBlock(markProps);
        Check(markProps.GetFloat("_MarkCoverage")==1&&Math.Abs(markProps.GetColor("_MarkColour").r-.7)<.001,"Cached appearance invalidates when actual pigment changes");
        RefreshPortableRoot(markedRoot,markedItem);markedSkin.GetPropertyBlock(markProps);Check(markProps.GetFloat("_HasFur")==1&&markProps.GetFloat("_Wearer")==1,"Repeated cached appearance retains actual fur and player visibility (fur="+markProps.GetFloat("_HasFur")+", wearer="+markProps.GetFloat("_Wearer")+")");
        markedItem.PigmentMarked=false;RefreshPortableRoot(markedRoot,markedItem);markedSkin.GetPropertyBlock(markProps);Check(markProps.GetFloat("_MarkCoverage")==0,"Removing pigment refreshes the same native garment skin");
        var coat=garments[0];Check(MovePossession(coat.Id,PossessionPlace.Ground),"Take coat off without losing it");UpdateInventoryVisuals();
        var folded=garmentVisuals[inventoryVisuals[coat.Id]];Check(!folded.Skin.enabled&&folded.Folded.All(r=>r.enabled),"Removing clothing restores the folded ground item");
        Check(MovePossession(coat.Id,PossessionPlace.Torso),"Re-equip the same coat");UpdateInventoryVisuals();
        var hood=garments[3];var hoodVisual=garmentVisuals[inventoryVisuals[hood.Id]];
        Check(hoodVisual.HoodHair.All(r=>!r.enabled),"Hood covers hair without scalp clipping");
        Check(MovePossession(hood.Id,PossessionPlace.Ground),"Remove hood");UpdateInventoryVisuals();
        Check(hoodVisual.HoodHair.Where((r,i)=>hoodVisual.HairEnabled[i]).All(r=>r.enabled),"Removing hood restores the wearer's original hair");
        Check(MovePossession(hood.Id,PossessionPlace.Head),"Put hood back on");UpdateInventoryVisuals();
        int alternate=(inventoryPreviewActor.Definition.Variant[0]-'A')%2==0?1:0;var npc=CreateHuman(alternate,9051);RecordModel("comparison",npc);var npcCoat=PortableTechnology.Create(PossessionKind.FurCoat,Position,"deer",1);npcCoat.Place=PossessionPlace.Torso;
        var npcProp=CreatePossessionVisual(npcCoat,30);npcProp.transform.SetParent(npc.Root.transform,false);var bones=npc.Root.GetComponentsInChildren<Transform>(true).GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First());
        PosePortableWear(npcProp,npcCoat,npc.Root.transform,bones);var properties=new MaterialPropertyBlock();garmentVisuals[npcProp].Skin.GetPropertyBlock(properties);
        Check(properties.GetFloat("_Wearer")==0,"Another person's outfit is not clipped by first-person player visibility");
        var visualNpc=garmentVisuals[npcProp];var poseMesh=new Mesh();
        for(int frame=0;frame<30;frame++)AnimateHuman(npc,2.5f,false,false,1f/30);
        PosePortableWear(npcProp,npcCoat,npc.Root.transform,bones);visualNpc.Skin.BakeMesh(poseMesh,true);
        var points=poseMesh.vertices;var worldBounds=new Bounds(visualNpc.Skin.transform.TransformPoint(points[0]),Vector3.zero);foreach(var p in points)worldBounds.Encapsulate(visualNpc.Skin.transform.TransformPoint(p));
        Check(points.All(p=>float.IsFinite(p.x)&&float.IsFinite(p.y)&&float.IsFinite(p.z))&&worldBounds.size.y>.5f&&worldBounds.size.y<1.8f&&worldBounds.size.x<2,"Native walking pose retains finite, metre-scale garment geometry");
        foreach(var node in npc.Root.GetComponentsInChildren<Transform>(true))node.gameObject.layer=29;
        npc.Root.transform.position=inventoryPreviewRoot.transform.position+Vector3.right*30;PosePortableWear(npcProp,npcCoat,npc.Root.transform,bones);
        float npcHeight=(bones["head"].position-bones["foot_l"].position).magnitude+.12f;
        inventoryPreviewCamera.transform.position=npc.Root.transform.position+(npc.Root.transform.forward+npc.Root.transform.right*.4f).normalized*npcHeight*2.5f+Vector3.up*npcHeight*.6f;
        inventoryPreviewCamera.transform.LookAt(npc.Root.transform.position+Vector3.up*npcHeight*.53f);yield return Shot("clothes-npc-walking");
        DestroyInventoryVisual(npcProp);var comparisonGear=new List<GameObject>();
        foreach(var kind in new[]{PossessionKind.WovenTunic,PossessionKind.WovenTrousers,PossessionKind.LeatherBoots,PossessionKind.WoolCloak,PossessionKind.HideHood})
        {
            var item=PortableTechnology.Create(kind,Position);item.Place=PortableTechnology.Wear(item).Value;var gear=CreatePossessionVisual(item,29);gear.transform.SetParent(npc.Root.transform,false);PosePortableWear(gear,item,npc.Root.transform,bones);comparisonGear.Add(gear);
        }
        inventoryPreviewCamera.transform.position=npc.Root.transform.position+(npc.Root.transform.forward+npc.Root.transform.right*.35f).normalized*npcHeight*2.5f+Vector3.up*npcHeight*.6f;inventoryPreviewCamera.transform.LookAt(npc.Root.transform.position+Vector3.up*npcHeight*.53f);yield return Shot("clothes-comparison-cloak-front");
        inventoryPreviewCamera.transform.position=npc.Root.transform.position+(-npc.Root.transform.forward+npc.Root.transform.right*.2f).normalized*npcHeight*2.5f+Vector3.up*npcHeight*.6f;inventoryPreviewCamera.transform.LookAt(npc.Root.transform.position+Vector3.up*npcHeight*.53f);yield return Shot("clothes-comparison-cloak-back");
        inventoryPreviewCamera.transform.position=npc.Root.transform.position-npc.Root.transform.forward*npcHeight*.7f+npc.Root.transform.right*npcHeight*.12f+Vector3.up*npcHeight*.2f;inventoryPreviewCamera.transform.LookAt(npc.Root.transform.position+Vector3.up*npcHeight*.17f);yield return Shot("clothes-comparison-cuff-detail");
        foreach(var gear in comparisonGear)DestroyInventoryVisual(gear);Destroy(poseMesh);DestroyHuman(npc);
        Inventory.Validate();Check(PaleolithicClothing.Insulation(Inventory)>.85,"Native inventory supplies full cold outfit protection");
        inventoryPreviewYaw=25;RenderInventoryPreview();yield return Shot("clothes-outfit");
        float detailHeight=HumanActualEye(inventoryPreviewActor)+.13f*inventoryPreviewActor.Root.transform.localScale.y;
        inventoryPreviewYaw=0;RenderInventoryPreview();inventoryPreviewCamera.transform.localPosition=new Vector3(detailHeight*.2f,detailHeight*.8f,-detailHeight*.85f);inventoryPreviewCamera.transform.LookAt(inventoryPreviewRoot.transform.position+Vector3.up*detailHeight*.78f);yield return Shot("clothes-pack-hood-detail");
        inventoryPreviewYaw=180;RenderInventoryPreview();inventoryPreviewCamera.transform.localPosition=new Vector3(0,detailHeight*.9f,-detailHeight*.65f);inventoryPreviewCamera.transform.LookAt(inventoryPreviewRoot.transform.position+Vector3.up*detailHeight*.88f);yield return Shot("clothes-hood-face-detail");
        // Inspect a small set of real equipped outfits on the same native actor.
        // These are camera receipts for review, not an assertion of art quality.
        foreach(var old in Inventory.Items.Where(i=>i.Place==PossessionPlace.Torso||i.Place==PossessionPlace.Legs||i.Place==PossessionPlace.Feet).ToArray())Check(MovePossession(old.Id,PossessionPlace.Ground),"Remove previous fitted outfit: "+old.Kind);
        var linen=PortableTechnology.Create(PossessionKind.WovenTunic,Position);var trousers=PortableTechnology.Create(PossessionKind.WovenTrousers,Position);var boots=PortableTechnology.Create(PossessionKind.LeatherBoots,Position);
        foreach(var item in new[]{linen,trousers,boots}){Inventory.Items.Add(item);Check(MovePossession(item.Id,PortableTechnology.Wear(item).Value),"Equip actual textile outfit: "+item.Kind);}UpdateInventoryVisuals();
        inventoryPreviewYaw=160;RenderInventoryPreview();inventoryPreviewCamera.transform.localPosition=new Vector3(detailHeight*.12f,detailHeight*.18f,-detailHeight*.65f);inventoryPreviewCamera.transform.LookAt(inventoryPreviewRoot.transform.position+Vector3.up*detailHeight*.13f);yield return Shot("clothes-leather-boots-detail");
        foreach(var pose in new[]{(180f,"front"),(0f,"back"),(90f,"side")}){inventoryPreviewYaw=pose.Item1;RenderInventoryPreview();yield return Shot("clothes-linen-"+pose.Item2);}
        for(int frame=0;frame<18;frame++)AnimateHuman(inventoryPreviewActor,2.5f,false,false,1f/30);inventoryPreviewYaw=145;RenderInventoryPreview();yield return Shot("clothes-linen-walking");CheckCoverage(trousers,false,true);CheckBootOverlap(boots,trousers);
        var cloak=PortableTechnology.Create(PossessionKind.WoolCloak,Position);Inventory.Items.Add(cloak);Check(MovePossession(cloak.Id,PossessionPlace.OuterTorso),"Equip the actual wool cloak over the linen tunic");UpdateInventoryVisuals();
        Check(linen.Place==PossessionPlace.Torso&&cloak.Place==PossessionPlace.OuterTorso&&Inventory.Items.Contains(linen)&&Inventory.Items.Contains(cloak),"Linen tunic and outer cloak retain separate real equipment attachments");
        inventoryPreviewYaw=180;RenderInventoryPreview();
        foreach(var layer in new[]{linen,cloak})
        {
            var layeredRoot=inventoryPreviewGear.First(g=>portableRoots.TryGetValue(g,out var p)&&p==layer);
            Check(garmentVisuals.TryGetValue(layeredRoot,out var actualLayer)&&actualLayer.Skin.enabled&&actualLayer.Skin.gameObject.activeInHierarchy,"The native portrait retains a rendered clothing layer: "+layer.Kind);
        }
        yield return Shot("clothes-wool-cloak-front");inventoryPreviewYaw=0;RenderInventoryPreview();yield return Shot("clothes-wool-cloak-back");
        Check(MovePossession(cloak.Id,PossessionPlace.Ground)&&MovePossession(linen.Id,PossessionPlace.Ground),"Remove both actual layered garments before mail");var mail=earlyMail;Check(MovePossession(mail.Id,PossessionPlace.Torso),"Equip actual mail shirt");UpdateInventoryVisuals();
        inventoryPreviewYaw=180;RenderInventoryPreview();yield return Shot("clothes-mail-front");inventoryPreviewYaw=120;RenderInventoryPreview();yield return Shot("clothes-mail-walking");
        foreach(var item in new[]{trousers,boots,mail})
        {
            var skin=garmentVisuals[inventoryVisuals[item.Id]].Skin;var tags=new List<Vector2>();skin.sharedMesh.GetUVs(1,tags);float surface=item.Kind==PossessionKind.WovenTrousers?11:item.Kind==PossessionKind.LeatherBoots?14:16;
            Check(tags.Count==skin.sharedMesh.vertexCount&&tags.All(t=>t.x==surface),"Fitted pattern uses requested real material: "+item.Kind);
        }
        Inventory.Validate();SetInventoryOpen(false);
    }
}
