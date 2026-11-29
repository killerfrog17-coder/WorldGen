using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WorldGen.Core;

public sealed partial class LocalTerrainExplorer
{
    Vector2 portableContextScroll;float inventoryMiddleScroll;
    void DrawEquipmentStorage(Rect middle,float y,float inset,float cell,float scale)
    {
        var clip=new Rect(middle.x+inset,y,middle.width-2*inset-14*scale,middle.yMax-y-13*scale);float height=0;
        // Worn equipment and its separate outer layer remain easy to equip or remove.
        foreach(var worn in Inventory.Items.Where(p=>PortableTechnology.Worn(p.Place)&&p.Place!=PossessionPlace.OuterTorso))
        {
            float row=clip.y+height-inventoryMiddleScroll;
            if(row>=clip.y&&row+54*scale<=clip.yMax)
            {
                DrawInventoryItem(new Rect(clip.x,row,54*scale,54*scale),new NearbyPossession{Item=worn},scale);
                InventoryLabel(new Rect(clip.x+64*scale,row+5*scale,clip.width-64*scale,44*scale),worn.Name,Mathf.RoundToInt(14*scale),InventoryGold);
            }
            height+=65*scale;
        }
        var outer=Inventory.Items.FirstOrDefault(p=>p.Place==PossessionPlace.OuterTorso);float outerY=clip.y+height-inventoryMiddleScroll;
        var outerSlot=new Rect(clip.x,outerY,clip.width,54*scale);
        if(outerY>=clip.y&&outerY+54*scale<=clip.yMax)
        {
            InventoryFill(outerSlot,new Color(.08f,.11f,.12f));InventoryOutline(outerSlot,InventoryLine);inventoryZones.Add(new InventoryZone{Rect=outerSlot,Clip=clip,Place=PossessionPlace.OuterTorso});
            if(outer!=null)DrawInventoryItem(new Rect(clip.x,outerY,54*scale,54*scale),new NearbyPossession{Item=outer},scale);
            InventoryLabel(new Rect(clip.x+64*scale,outerY+5*scale,clip.width-64*scale,44*scale),"Outer layer\n"+(outer?.Name??"Drop a cloak here"),Mathf.RoundToInt(14*scale),InventoryGold);
        }
        height+=65*scale;
        var containers=Inventory.WornContainers.Concat(Inventory.Items.Where(p=>p.ContainerWidth>0&&(p.Place==PossessionPlace.LeftHand||p.Place==PossessionPlace.RightHand||p.Place==PossessionPlace.Container&&PortableTechnology.Belt(Inventory.Find(p.ContainerId))&&Inventory.Carried(p)))).Distinct().ToArray();
        foreach(var bag in containers)
        {
            float row=clip.y+height-inventoryMiddleScroll;
            if(row>=clip.y&&row+26*scale<=clip.yMax)InventoryLabel(new Rect(clip.x,row,clip.width,26*scale),bag.Name+"  "+bag.ContainerWidth+" x "+bag.ContainerHeight,Mathf.RoundToInt(14*scale),InventoryGold);
            DrawInventoryGrid(bag,new Rect(clip.x,row+30*scale,bag.ContainerWidth*cell,bag.ContainerHeight*cell),cell,clip);height+=bag.ContainerHeight*cell+48*scale;
        }
        if(containers.Length==0)
        {
            float row=clip.y+height-inventoryMiddleScroll;
            if(row>=clip.y&&row+50*scale<=clip.yMax)InventoryLabel(new Rect(clip.x,row,clip.width,50*scale),"No carrier equipped. Hold items, or make carrying equipment.",Mathf.RoundToInt(15*scale));
            height+=60*scale;
        }
        inventoryMiddleScroll=Mathf.Clamp(inventoryMiddleScroll,0,Mathf.Max(0,height-clip.height));
        if(height>clip.height)inventoryMiddleScroll=GUI.VerticalScrollbar(new Rect(middle.xMax-inset-11*scale,clip.y,11*scale,clip.height),inventoryMiddleScroll,clip.height,0,height);
        if(inventoryContext==null&&Event.current.type==EventType.ScrollWheel&&clip.Contains(Event.current.mousePosition)){inventoryMiddleScroll=Mathf.Clamp(inventoryMiddleScroll+Event.current.delta.y*cell,0,Mathf.Max(0,height-clip.height));Event.current.Use();}
    }
    void DrawPortableContext(float scale)
    {
        if(inventoryContext==null)return;var p=inventoryContext.Item;var job=CraftFor(p.Id);var available=CraftAccessible();
        var recipes=job!=null?(PortableCrafting.IsJob(job)?new[]{PortableCrafting.Recipe(job.RecipeId)}:Array.Empty<PortableRecipe>()):PortableCrafting.Recipes.Where(r=>r.Accepts(p)).ToArray();
        var legacy=job!=null?(PortableCrafting.IsJob(job)?Array.Empty<ItemCraftAction>():new[]{job.Action}):StoneCrafting.Rock(p)?new[]{ItemCraftAction.Flake}:WoodCrafting.Wood(p)?
            (p.Kind==PossessionKind.Branch?new[]{ItemCraftAction.TrimBranch,ItemCraftAction.StripBark,ItemCraftAction.DiggingStick,ItemCraftAction.WoodenSpear}:p.Kind==PossessionKind.TrimmedPole?new[]{ItemCraftAction.StripBark,ItemCraftAction.DiggingStick,ItemCraftAction.WoodenSpear}:new[]{ItemCraftAction.StripBark}):Array.Empty<ItemCraftAction>();
        string blockedTooltip="";
        float width=390*scale;float height=Mathf.Min(Screen.height-24*scale,(220+(recipes.Length+legacy.Length)*34)*scale);
        var rect=new Rect(Mathf.Clamp(inventoryMenuAt.x,0,Screen.width-width),Mathf.Clamp(inventoryMenuAt.y,0,Screen.height-height),width,height);inventoryContextRect=rect;
        InventoryFill(rect,new Color(.075f,.1f,.11f));InventoryOutline(rect,InventoryGold);GUILayout.BeginArea(new Rect(rect.x+8*scale,rect.y+8*scale,rect.width-16*scale,rect.height-16*scale));
        portableContextScroll=GUILayout.BeginScrollView(portableContextScroll);
        var label=new GUIStyle(GUI.skin.label){fontSize=Mathf.RoundToInt(13*scale),wordWrap=true};
        string detail=StoneCrafting.Rock(p)?StoneCrafting.Material(p)+". "+(StoneCrafting.FractureQuality(p)>0?"Can produce cutting flakes.":"Unsuitable for flaking."):WoodCrafting.Wood(p)?WoodDescription(p):p.Name;
        if(!string.IsNullOrEmpty(p.AppearanceSpecies))detail+=" - material from "+PortableTechnology.SpeciesName(p.AppearanceSpecies)+".";
        GUILayout.Label(detail,label);
        if(ItemUseRules.Profile(p).Weapon)GUILayout.Label("Condition "+Math.Round(ItemUseRules.Condition(p)*100)+"%"+((PortableTechnology.Item(p.Kind)?.Capability&(CraftCapability.Cut|CraftCapability.Scrape))!=0?" · edge "+Math.Round(p.EdgeSharpness*100)+"%":"")+(p.HaftBonded?" - bonded haft":""),label);
        void ActionButton(string title,bool ready,string reason,Action run)
        {
            bool enabled=GUI.enabled;GUI.enabled=enabled&&ready;if(GUILayout.Button(new GUIContent(title,ready?"":reason),InventoryControlStyle(GUI.skin.button,scale),GUILayout.Height(30*scale)))run();GUI.enabled=enabled;
            if(!ready&&GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition))blockedTooltip=reason;
        }
        if(Foraging.Food(p))
        {
            GUILayout.Label(Math.Round(p.MassKg*1000)+" g · "+Math.Round(p.MassKg*p.FoodKcalPerKg*(p.Burnt?.5:1))+" kcal",label);
            ActionButton("Eat a portion",true,"",()=>EatPossession(p,false));
            ActionButton("Taste a small sample",true,"",()=>EatPossession(p,true));
        }
        if(p.PropaguleViable&&p.CropFamily>0)
        {
            DrawCropDimensions(p);
            string why=PlayerCropReason(p);
            ActionButton("Prepare and sow a small grain plot",why.Length==0,why,()=>BeginCropPatch(p));
        }
        else if(p.PropaguleViable)
        {
            string why=PlayerWildPlantReason(p);
            ActionButton(p.Kind==PossessionKind.EdibleRoot?"Transplant a small wild-root patch":"Sow the seeds in a few whole berries",why.Length==0,why,()=>BeginWildPlantPatch(p));
        }
        if(PaleolithicWater.Vessel(p))
        {
            GUILayout.Label(p.WaterLitres.ToString("0.##")+" / "+PaleolithicWater.Capacity(p).ToString("0.##")+" L"+(p.WaterLitres>0?" - "+PaleolithicWater.Quality(p).Name+(p.WaterBoiled?" (boiled)":" (untreated)"):""),label);
            bool source=AimedWater(float.PositiveInfinity)!=null,space=PaleolithicWater.Space(p)>.001;
            ActionButton("Fill from water",source&&space,space?"Look at water within reach.":"The vessel is full.",()=>{FillWaterVessel(p);inventoryContext=null;});
            ActionButton("Drink a mouthful",p.WaterLitres>0,"The vessel is empty.",()=>{DrinkWaterVessel(p);inventoryContext=null;});
            var boilReason=StoneBoilReason(p);ActionButton("Boil with heated stones",boilReason.Length==0,boilReason,()=>BeginStoneBoiling(p));
            ActionButton("Pour out water",p.WaterLitres>0,"The vessel is empty.",()=>{EmptyWaterVessel(p);inventoryContext=null;});
        }
        if(CopperCrafting.GreenGear(p)||p.Kind==PossessionKind.StoneCastingMold)GUILayout.Label(p.Dried?"Dry; ready for firing or casting.":"Drying "+Math.Round(p.DryingSeconds/(p.Kind==PossessionKind.StoneCastingMold?CopperCrafting.MoldDrySeconds:CopperCrafting.DrySeconds)*100)+"%",label);
        if(p.Kind==PossessionKind.StoneCastingMold)GUILayout.Label("Prepared cavity: "+(p.CopperMoldShape==CopperProduct.FlatAxe?"flat axe head":"awl"),label);
        if(p.Copper!=null)GUILayout.Label(p.Copper.CopperKg.ToString("0.###")+" kg copper | "+p.Copper.TemperatureC.ToString("0")+" C"+(p.Copper.Ore?" in ore":p.Copper.Cracked?" | cracked":" | work hardness "+Math.Round(p.Copper.Hardness*100)+"%"),label);
        if(PaleolithicClay.Green(p))GUILayout.Label(p.Dried?"Air-dried; ready for a well-fueled fire.":"Drying "+Math.Round(p.DryingSeconds/PaleolithicClay.DrySeconds*100)+"%",label);
        if(PortableFire.Item(p))
        {
            GUILayout.Label((PortableFire.Burning(p)?"Alight":"Unlit")+(p.FireRemainingSeconds>0?" - "+Math.Ceiling(p.FireRemainingSeconds/60)+" min fuel":""),label);
            var fireReason=LightPortableReason(p);ActionButton(p.Kind==PossessionKind.Torch?"Light torch":"Load or relight the ember nest",fireReason.Length==0,fireReason,()=>LightPortable(p));
            if(PortableFire.Burning(p))ActionButton("Extinguish",true,"",()=>ExtinguishPortable(p));
        }
        if(PaleolithicBinders.Haft(p)){var why=BondHaftReason(p);ActionButton("Seal the haft with adhesive",why.Length==0,why,()=>BeginBondHaft(p));}
        if(PaleolithicBinders.Paintable(p)){var why=PaintItemReason(p);ActionButton("Apply ochre markings",why.Length==0,why,()=>BeginPaintItem(p));}
        if(p.Kind==PossessionKind.DeadfallTrigger)ActionButton("Set out a deadfall",true,"",()=>BeginCampPlacement(p,CampKind.Deadfall));
        if((PortableTechnology.Capabilities(p)&CraftCapability.Chop)!=0){var why=HeavyLimbReason();ActionButton("Cut a thick reachable limb",why.Length==0,why,()=>CutHeavyLimb(p));}
        if(p.Kind==PossessionKind.StoneAxe||p.Kind==PossessionKind.StoneAdze){var why=DugoutLogReason(p);ActionButton("Hew a canoe log",why.Length==0,why,()=>CutDugoutLog(p));}
        if(CampRules.Plantable(p))ActionButton("Plant upright in the ground",true,"",()=>BeginCampPlacement(p,CampKind.Stake));
        if(CampRules.Tinder(p))ActionButton("Lay a campfire here",true,"",()=>BeginCampPlacement(p,CampKind.Fire));
        if(CampRules.Bedding(p))ActionButton("Spread as bedding",true,"",()=>BeginCampPlacement(p,CampKind.Bedding));
        if(p.Kind==PossessionKind.CampBundle&&p.BundledMaterials!=null)ActionButton("Untie the bundle",true,"",()=>{WitnessPropertyUse(p);NpcCampWork.Unbundle(Inventory,p,Position);inventoryNearbyAt=0;inventoryContext=null;});
        foreach(var action in legacy)
        {
            bool ok=CraftInputs(job?.WorkpieceId??p.Id,out _,out _,out string reason,action);
            ActionButton(job!=null?(job.Running?"Pause: ":"Resume: ")+WoodCrafting.Label(action):(p.CorePrepared&&action==ItemCraftAction.Flake?"Strike a controlled cutting flake":WoodCrafting.Label(action)),ok||job?.Running==true,reason,
                ()=>{if(job?.Running==true)PauseItemCraft(job);else StartInventoryKnapping(job?.WorkpieceId??p.Id,action);inventoryContext=null;});
        }
        foreach(var recipe in recipes)
        {
            if(recipe==null)continue;bool ok=PortableCrafting.Plan(Inventory,available,recipe,job?.WorkpieceId??p.Id,out _,out var reason);
            ActionButton(job!=null?(job.Running?"Pause: ":"Resume: ")+recipe.Name:recipe.Name,ok||job?.Running==true,reason,
                ()=>{if(job?.Running==true)PauseItemCraft(job);else StartPortableCraft(recipe.Id,job?.WorkpieceId??p.Id);inventoryContext=null;});
        }
        if(job!=null)ActionButton("Cancel work; keep materials",true,"",()=>{CancelItemCraft(job);});
        if(p.Kind==PossessionKind.DiggingStick)
        {
            ActionButton("Dig fibrous roots here",true,"",()=>{BeginDigging(p);inventoryContext=null;});
            var ochreReason=OchreDigReason();ActionButton("Dig ochre-rich earth here",ochreReason.Length==0,ochreReason,()=>BeginDigOchre(p));
            var clayReason=DigClayReason();ActionButton("Dig clay here",clayReason.Length==0,clayReason,()=>{BeginDigClay(p);inventoryContext=null;});
        }
        if(p.Kind==PossessionKind.HandLine||p.Kind==PossessionKind.FibreNet)ActionButton(p.Kind==PossessionKind.FibreNet?"Gather nearby fish":"Fish with hand-line",true,"",()=>{BeginFishing(p);inventoryContext=null;});
        if(worldToolWork!=null)ActionButton("Stop tool work",true,"",()=>{CancelWorldToolWork();inventoryContext=null;});
        GUILayout.Space(5*scale);
        var recipient=Inventory.Carried(p)?NpcGiftRecipient():null;
        if(recipient!=null)ActionButton((p.OwnerPerson==recipient.ResidentId?"Return to ":"Give to ")+recipient.Resident.Name,ActiveItemCraft==null&&worldToolWork==null,"Finish or pause the current work first.",()=>{if(GiveNpcItem(recipient,p))inventoryContext=null;});
        ActionButton("Hold in right hand",true,"",()=>{RequestPossession(p.Id,PossessionPlace.RightHand);inventoryContext=null;});
        ActionButton("Hold in left hand",true,"",()=>{RequestPossession(p.Id,PossessionPlace.LeftHand);inventoryContext=null;});
        ActionButton("Stow in worn carrier",true,"",()=>{RequestPossession(p.Id,PossessionPlace.Container,autoStow:true);inventoryContext=null;});
        var slot=PortableTechnology.Wear(p);if(slot.HasValue)ActionButton(slot.Value==PossessionPlace.OuterTorso?"Wear as an outer layer":"Wear on "+slot.Value.ToString().ToLowerInvariant(),true,"",()=>{RequestPossession(p.Id,slot.Value);inventoryContext=null;});
        ActionButton("Put on ground",true,"",()=>{RequestPossession(p.Id,PossessionPlace.Ground);inventoryContext=null;});
        GUILayout.EndScrollView();GUILayout.EndArea();
        if(blockedTooltip.Length>0)
        {
            float tooltipWidth=Math.Min(320*scale,Screen.width-24),tooltipHeight=label.CalcHeight(new GUIContent(blockedTooltip),tooltipWidth-20*scale)+16*scale;
            var mouse=Event.current.mousePosition;var tip=new Rect(Mathf.Clamp(mouse.x+16*scale,8,Screen.width-tooltipWidth-8),Mathf.Clamp(mouse.y+20*scale,8,Screen.height-tooltipHeight-8),tooltipWidth,tooltipHeight);
            InventoryFill(tip,new Color(.04f,.06f,.065f,.98f));InventoryOutline(tip,InventoryGold);GUI.Label(new Rect(tip.x+10*scale,tip.y+8*scale,tip.width-20*scale,tip.height-16*scale),blockedTooltip,label);
        }
        if(Event.current.type==EventType.MouseDown&&!rect.Contains(Event.current.mousePosition)){inventoryContext=null;portableContextScroll=Vector2.zero;Event.current.Use();}
    }
}
