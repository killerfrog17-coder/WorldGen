using System;
using System.Linq;
using UnityEngine;
using WorldGen.Core;

static partial class LocalScatterMeshes
{
    // All courses are batched into the ordinary house mesh and collider.
    // Separate wall material never borrows a hide roof's coat or UV patches.
    static int BuildNeolithicSurface(Builder b,CampBlueprint plan,CampComponent part,Vector3[] points)
    {
        void Quad(Vector3 a,Vector3 c,Vector3 d,Vector3 e,Color faceColor)
        {
            int at=b.V.Count;float w=Vector3.Distance(a,c),h=Vector3.Distance(a,e);
            b.Add(a,faceColor,Vector2.zero);b.Add(c,faceColor,new Vector2(w,0));b.Add(d,faceColor,new Vector2(w,h));b.Add(e,faceColor,new Vector2(0,h));b.Triangle(at,at+1,at+2);b.Triangle(at,at+2,at+3);
        }
        if(part.Kind==CampPartKind.RoofEarth)
        {
            for(int i=0;i+3<points.Length;i+=4)
            {
                var earth=new Color(.48f,.37f,.24f,0);Quad(points[i],points[i+1],points[i+2],points[i+3],earth);
                // Thin, exposed fascia around the hatch and perimeter; top
                // triangles remain exactly those shared with the Core opening.
                for(int e=0;e<3;e++){var a=points[i+e];var c=points[i+(e+1)%3];Quad(a,c,c-Vector3.up*.075f,a-Vector3.up*.075f,earth*.88f);}
            }
            return 0;
        }
        var a0=points[0];var a1=points[1];var top1=points[2];var top0=points[3];var along=(a1-a0).normalized;
        var across=Vector3.Cross(along,Vector3.up).normalized;float width=(float)NeolithicConstruction.WallWidth(plan.Wall),length=Vector3.Distance(a0,a1);
        var color=plan.Wall==CampWall.Daub?new Color(.56f,.42f,.28f,0):plan.Wall==CampWall.MudBrick?new Color(.63f,.49f,.32f,0):new Color(.47f,.46f,.4f,0);
        foreach(int side in new[]{-1,1}){var n=across*(width*.5f*side);Quad(a0+n,a1+n,top1+n,top0+n,color*.84f);}
        Quad(a0-across*width*.5f,a0+across*width*.5f,top0+across*width*.5f,top0-across*width*.5f,color);
        Quad(a1-across*width*.5f,a1+across*width*.5f,top1+across*width*.5f,top1-across*width*.5f,color);
        Quad(top0-across*width*.5f,top1-across*width*.5f,top1+across*width*.5f,top0+across*width*.5f,color);
        if(plan.Wall==CampWall.Daub)return 0;
        float height=Mathf.Max(top0.y-a0.y,top1.y-a1.y),course=plan.Wall==CampWall.MudBrick?.16f:.22f,brick=plan.Wall==CampWall.MudBrick?.36f:.4f;
        int rows=Mathf.CeilToInt(height/course);
        for(int row=0;row<rows;row++)
        {
            float offset=(row%2)*brick*.5f;int count=Mathf.CeilToInt((length+offset)/brick);
            for(int k=0;k<count;k++)
            {
                float start=Mathf.Max(0,k*brick-offset)+.007f,end=Mathf.Min(length,(k+1)*brick-offset)-.007f;if(end<=start)continue;
                float t0=start/length,t1=end/length,low=a0.y+row*course+.006f,high=Mathf.Min(a0.y+(row+1)*course-.006f,Mathf.Min(Mathf.Lerp(top0.y,top1.y,t0),Mathf.Lerp(top0.y,top1.y,t1)));if(high<=low)continue;
                var left=a0+along*start;var right=a0+along*end;
                float shade=.93f+((row*13+k*7)%11)*.012f;var tint=color*new Color(shade,shade,shade,1);
                if(plan.Wall==CampWall.Stone)
                {
                    int first=b.V.Count;var centre=(left+right)*.5f+Vector3.up*((low+high)*.5f-a0.y);
                    b.Crown(Vector3.zero,new Vector3((end-start)*.55f,(high-low)*.53f,width*.55f),7,3,tint,row*137+k+part.Key.Length,.12f);
                    for(int v=first;v<b.V.Count;v++){var p=b.V[v];b.V[v]=centre+along*p.x+Vector3.up*p.y+across*p.z;}
                }
                else foreach(int side in new[]{-1,1})
                {
                    var n=across*(side*(width*.5f+.008f));Vector3 At(Vector3 q,float y)=>new Vector3(q.x,y,q.z)+n;
                    Quad(At(left,low),At(right,low),At(right,high),At(left,high),tint);
                }
            }
        }
        return plan.Wall==CampWall.Stone?0:8;
    }
}

public sealed partial class LocalTerrainExplorer
{
    CampWall neolithicWallChoice;bool neolithicFlatChoice,neolithicHatchChoice;int dwellingFrameChoice;
    public void DrawNeolithicHousingChoices()
    {
        GUILayout.Label("Dwelling walls");GUILayout.BeginHorizontal();
        foreach(var choice in new[]{CampWall.Wattle,CampWall.Daub,CampWall.MudBrick,CampWall.Stone})
        {string label=choice==CampWall.MudBrick?"Mudbrick":choice.ToString();if(GUILayout.Toggle(neolithicWallChoice==choice,label,"Button"))neolithicWallChoice=choice;}
        GUILayout.EndHorizontal();neolithicFlatChoice=GUILayout.Toggle(neolithicFlatChoice,"Flat timber and packed-earth roof");
        if(neolithicFlatChoice)neolithicHatchChoice=GUILayout.Toggle(neolithicHatchChoice,"Roof hatch with exterior and interior ladders");else neolithicHatchChoice=false;
        GUILayout.Label("Timber construction");GUILayout.BeginHorizontal();
        if(GUILayout.Toggle(dwellingFrameChoice==0,"Earlier post-built","Button"))dwellingFrameChoice=0;
        if(GUILayout.Toggle(dwellingFrameChoice==1,"Joined hall","Button"))dwellingFrameChoice=1;
        if(GUILayout.Toggle(dwellingFrameChoice==3,"Braced frame","Button"))dwellingFrameChoice=3;
        GUILayout.EndHorizontal();
        GUILayout.Label("Wall and roof choices require their actual building materials.");GUILayout.Space(6);
    }
    public void ApplyNeolithicHousingChoices(CampBlueprint plan)
    {
        if(plan==null||!PermanentDwellings.Design(plan.Design))return;plan.Wall=neolithicWallChoice;plan.FlatRoof=neolithicFlatChoice;plan.RoofEntry=neolithicHatchChoice&&neolithicFlatChoice;
        if(dwellingFrameChoice>0){plan.Design=CampDesign.FreeformHouse;plan.BuildingEra=dwellingFrameChoice;plan.RoofEntry=false;if(plan.Wall==CampWall.Wattle)plan.Wall=CampWall.Daub;plan.StoneFootings=true;}
    }
    CampObject neolithicLadder;Vector3[] neolithicLadderPath;int neolithicLadderStep;
    bool NeolithicLadderBusy=>neolithicLadderPath!=null;
    double constructionDryAt;
    void UpdateNeolithicConstructionItems()
    {
        UpdateLaterDoors();
        if(Time.unscaledTimeAsDouble<constructionDryAt)return;constructionDryAt=Time.unscaledTimeAsDouble+1;
        foreach(var p in Inventory.Items)if(NeolithicConstruction.Green(p))NeolithicConstruction.CatchUp(p,PlayerRules.SolarDays,p.Place==PossessionPlace.Ground&&CurrentWeather.TemperatureC>0?CurrentWeather.RainMmPerHour:1,CurrentWeather.Humidity);
    }
    bool NeolithicLadderTarget(float maximum,out CampObject house,out Vector3[] path,out bool down)
    {
        house=null;path=null;down=false;float nearest=Mathf.Min(maximum,1.6f);var eye=view.transform.position;var forward=view.transform.forward;
        foreach(var candidate in Camp.Objects)
        {
            var plan=candidate.Blueprint;if(plan==null||!plan.RoofEntry||!CampBlueprints.Complete(plan)||(candidate.Position-Position).Length*frame.RadiusM>25)continue;
            var origin=BlueprintOrigin(candidate);var rotation=Quaternion.Euler(0,(float)candidate.Heading,0);
            foreach(bool inside in new[]{false,true})
            {
                var route=NeolithicConstruction.LadderRoute(plan,inside);if(route.Length==0)continue;
                var world=route.Select(p=>origin+rotation*new Vector3((float)p.X,(float)p.Y,(float)p.Z)).ToArray();
                foreach(bool descend in new[]{false,true})
                {
                    var end=descend?world[world.Length-1]:world[0];float distance=Vector3.Distance(PlayerFeet(),end);
                    if(distance>nearest||Mathf.Abs(PlayerFeet().y-end.y)>.65f)continue;
                    var aim=transform.TransformPoint(end+Vector3.up*.85f)-eye;if(Vector3.Dot(aim.normalized,forward)<.65f)continue;
                    if(TraceCombatObstacle(new Ray(eye,aim.normalized),Mathf.Max(0,aim.magnitude-.12f),checkGround:false)!=null)continue;
                    // Real doorway access remains available to NPCs. Player
                    // ladder interaction is only exposed at its reachable ends.
                    house=candidate;path=world;down=descend;nearest=distance;
                }
            }
        }
        return house!=null;
    }
    string NeolithicHousingPrompt(float maximum)
    {
        if(NeolithicLadderBusy)return "Climbing ladder";
        string door=LaterDoorPrompt(maximum);if(door!=null)return door;
        return NeolithicLadderTarget(maximum,out _,out _,out bool down)?(down?"Climb down ladder [E]":"Climb roof ladder [E]"):null;
    }
    bool TryNeolithicHousingInteract(float maximum)
    {
        if(NeolithicLadderBusy)return true;
        if(TryLaterDoorInteract(maximum))return true;
        if(!NeolithicLadderTarget(maximum,out var house,out var path,out bool down))return false;
        if(motion.Flying||motion.Swimming||Vitals.Incapacitated){InventoryFeedback("Stand beside the ladder to climb.");return true;}
        if(down)Array.Reverse(path);neolithicLadder=house;neolithicLadderPath=(new[]{PlayerFeet()}).Concat(path).ToArray();neolithicLadderStep=1;
        survivalSprinting=false;return true;
    }
    void UpdateNeolithicLadder(float dt)
    {
        if(!NeolithicLadderBusy)return;
        if(neolithicLadder==null||!Camp.Objects.Contains(neolithicLadder)||DeathVisible){neolithicLadderPath=null;neolithicLadder=null;return;}
        var feet=PlayerFeet();var target=neolithicLadderPath[neolithicLadderStep];var next=Vector3.MoveTowards(feet,target,Mathf.Clamp(dt,0,.1f)*.85f);
        motion.Place(next.x+originX,next.z+originZ,next.y);
        if((next-target).sqrMagnitude<.00001f&&++neolithicLadderStep>=neolithicLadderPath.Length){neolithicLadderPath=null;neolithicLadder=null;InventoryFeedback("You step off the ladder.");}
    }
}
