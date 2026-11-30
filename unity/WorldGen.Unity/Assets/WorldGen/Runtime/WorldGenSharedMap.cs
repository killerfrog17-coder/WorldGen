using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class WorldGenRuntime
{
    const int SharedMapLayer=29;
    static readonly Layer[] SharedMapBaseLayers=GlobeView.VisibleLayers.Where(l=>l!=Layer.Simulation).ToArray();
    public bool SharedWorldMapActive=>terrainExplorer!=null&&terrainExplorer.MapVisible;
    bool sharedBaseMenu,sharedHistoryMenu,sharedMapHasSelection;
    Vector2 sharedMapMenuScroll;V sharedMapSelection;World sharedMapOpenedWorld;
    Dictionary<long,V> sharedSettlementPositions=new Dictionary<long,V>();World sharedSettlementPositionWorld;
    V SharedSettlementPosition(Prehistory.SettlementSite site)
    {
        if(ReferenceEquals(sharedSettlementPositionWorld,world)&&sharedSettlementPositions.TryGetValue(site.Band,out var position))return position;
        QueueVisibleCityLocation(site);return site.Position;
    }
    Rect SharedMapMenuRect=>new Rect(Screen.width-300,52,292,Mathf.Min(440,Screen.height-108));
    static void AssignSharedMapLayer(GameObject root)
    {
        if(root==null)return;
        foreach(var child in root.GetComponentsInChildren<Transform>(true))child.gameObject.layer=SharedMapLayer;
    }
    void EnsureSharedMapLayers()
    {
        if(globe!=null&&globe.layer!=SharedMapLayer)AssignSharedMapLayer(globe);
        if(borderRoot!=null&&borderRoot.layer!=SharedMapLayer)AssignSharedMapLayer(borderRoot);
    }
    void LateUpdate(){EnsureSharedMapLayers();}
    void SetSharedMapVisible(bool open)
    {
        if(cameraView==null)return;
        dragging=false;sharedBaseMenu=sharedHistoryMenu=false;
        cameraView.enabled=open;
        if(globe!=null)globe.SetActive(open);
        if(!open)return;
        sharedSettlementPositions=terrainExplorer.KnownSettlementPositions();sharedSettlementPositionWorld=world;
        SetProjection(Projection.Map);humanPlaying=false;
        if(sharedMapOpenedWorld!=world)
        {
            sharedMapOpenedWorld=world;layer=preferredLayer=Layer.Satellite;
            humanOverlayOpacity=0;satelliteOpacity=1;mapZoom=.15f;
            RecenterSharedMap();
        }
        sharedMapSelection=terrainExplorer.Position;sharedMapHasSelection=true;
        EnsureSharedMapLayers();UpdateHumanPalette();ApplyCachedDisplay();
        UpdateSharedMapView();
    }
    void RecenterSharedMap()
    {
        if(terrainExplorer==null)return;var p=terrainExplorer.Position;
        centerLongitude=(float)(Math.Atan2(p.Y,p.X)*180/Math.PI);
        mapPan=new Vector3(0,(float)(Math.Asin(Math.Max(-1,Math.Min(1,p.Z)))*2/Math.PI),0);
    }
    void UpdateSharedMapView()
    {
        if(!SharedWorldMapActive||cameraView==null)return;
        cameraView.enabled=true;cameraView.cullingMask=1<<SharedMapLayer;
        cameraView.rect=new Rect(0,DockHeight/Screen.height,1,1-(52f+DockHeight)/Screen.height);
        cameraView.orthographic=true;
        cameraView.orthographicSize=Math.Max(1f,2f/cameraView.aspect)*Mathf.Min(1f,mapZoom);
        float limit=Mathf.Max(0,1-cameraView.orthographicSize);mapPan.y=Mathf.Clamp(mapPan.y,-limit,limit);
        cameraView.transform.position=new Vector3(mapPan.x,mapPan.y,-3.2f);
        if(globe!=null){globe.SetActive(true);globe.transform.rotation=Quaternion.identity;globe.transform.position=new Vector3(-centerLongitude/90,0,0);}
        EnsureSharedMapLayers();UpdateSharedMapTiles();
        if(!Application.isFocused||saveDialog)return;
        var key=Keyboard.current;
        if(key!=null&&GUIUtility.keyboardControl==0)
        {
            if(key.cKey.wasPressedThisFrame)settlementMarkerMode=SettlementMarkers.Next(settlementMarkerMode);
            if(key.rKey.wasPressedThisFrame){showRivers=!showRivers;ApplyCachedDisplay();}
            if(key.pKey.wasPressedThisFrame&&sharedMapHasSelection&&play.Mode!=GameMode.Survival)TeleportSharedSelection();
        }
        var mouse=Mouse.current;if(mouse==null)return;var pos=mouse.position.ReadValue();
        var gui=new Vector2(pos.x,Screen.height-pos.y);
        bool surface=cameraView.pixelRect.Contains(pos)&&!((sharedBaseMenu||sharedHistoryMenu)&&SharedMapMenuRect.Contains(gui));
        if(mouse.leftButton.wasPressedThisFrame&&surface){dragging=true;dragDistance=0;previousMouse=pos;}
        if(dragging&&mouse.leftButton.isPressed)
        {
            var delta=pos-previousMouse;dragDistance+=delta.magnitude;
            float scale=cameraView.orthographicSize*2/cameraView.pixelRect.height;
            centerLongitude=Mathf.Repeat(centerLongitude-delta.x*scale*90+180,360)-180;
            mapPan.y=Mathf.Clamp(mapPan.y-delta.y*scale,-1,1);previousMouse=pos;
        }
        if(mouse.leftButton.wasReleasedThisFrame&&dragging)
        {
            dragging=false;
            if(dragDistance<5&&surface)
            {
                var ray=cameraView.ScreenPointToRay(pos);var p=ray.GetPoint(-ray.origin.z/ray.direction.z);
                double lon=p.x*Math.PI/2+centerLongitude*Math.PI/180,lat=p.y*Math.PI/2;
                sharedMapSelection=new V(Math.Cos(lat)*Math.Cos(lon),Math.Cos(lat)*Math.Sin(lon),Math.Sin(lat));sharedMapHasSelection=true;selectedSettlement=null;
            }
        }
        if(surface)
        {
            float wheel=mouse.scroll.ReadValue().y;
            if(Math.Abs(wheel)>0){float steps=Math.Abs(wheel)>=20?wheel/120:wheel;mapZoom=Mathf.Clamp(mapZoom*Mathf.Exp(-steps*.22f),.0001f,1);}
        }
    }
    void DrawSharedGameplayMap()
    {
        if(!SharedWorldMapActive)return;
        GUI.skin=Theme();GUI.skin.label.wordWrap=true;GUI.color=GUI.contentColor=GUI.backgroundColor=Color.white;
        DrawSocietyMarks(true);
        GUI.Box(new Rect(0,0,Screen.width,52),"");GUI.Box(new Rect(0,Screen.height-DockHeight,Screen.width,DockHeight),"");
        GUI.Label(new Rect(12,13,120,28),"WORLD MAP");
        if(GUI.Button(new Rect(136,7,92,36),"Player"))RecenterSharedMap();
        if(GUI.Button(new Rect(234,7,108,36),"Whole world")){mapZoom=1;mapPan=Vector3.zero;centerLongitude=(float)play.PrimeMeridianLongitude;}
        double seconds=PlayCalendar.Seconds(play,world.Prehistory==null?0:SimulationTime.Seconds(world.Prehistory));
        GUI.Label(new Rect(354,13,Mathf.Max(80,Screen.width-1030),28),PlayCalendar.Date(seconds));
        if(GUI.Button(new Rect(Screen.width-600,7,170,36),GlobeView.LayerName(layer)+" ▾")){sharedBaseMenu=!sharedBaseMenu;sharedHistoryMenu=false;sharedMapMenuScroll=Vector2.zero;}
        string overlay=humanOverlayOpacity<=0?"Societies: off":historyOverlay==HistoryOverlay.HumanSpecies?"Human species":historyOverlay.ToString();
        if(GUI.Button(new Rect(Screen.width-424,7,190,36),overlay+" ▾")){sharedHistoryMenu=!sharedHistoryMenu;sharedBaseMenu=false;sharedMapMenuScroll=Vector2.zero;}
        if(GUI.Button(new Rect(Screen.width-228,7,148,36),SettlementMarkers.Name(settlementMarkerMode,Prehistory.Foraging(world.Prehistory))+" [C]"))settlementMarkerMode=SettlementMarkers.Next(settlementMarkerMode);
        if(GUI.Button(new Rect(Screen.width-74,7,66,36),"Close"))terrainExplorer.CloseSharedWorldMap();
        bool rivers=GUI.Toggle(new Rect(12,Screen.height-29,80,24),showRivers,"Rivers [R]");if(rivers!=showRivers){showRivers=rivers;ApplyCachedDisplay();}
        GUI.Label(new Rect(108,Screen.height-28,Screen.width-490,25),"Drag to pan · scroll to zoom · M/Esc to close");
        if(play.Mode!=GameMode.Survival&&sharedMapHasSelection&&GUI.Button(new Rect(Screen.width-160,Screen.height-30,150,25),resolvingCityVisit?"Locating city...":"Teleport [P]"))TeleportSharedSelection();
        if(SocietyPosition(terrainExplorer.Position,out var player))
        {GUI.color=new Color(1,.73f,.2f);GUI.DrawTexture(new Rect(player.x-4,player.y-4,8,8),Texture2D.whiteTexture);GUI.color=Color.white;GUI.Label(new Rect(player.x+7,player.y-10,60,24),"You");}
        if(sharedMapHasSelection&&SocietyPosition(sharedMapSelection,out var selected))
        {GUI.color=Color.white;GUI.DrawTexture(new Rect(selected.x-7,selected.y-1,14,2),Texture2D.whiteTexture);GUI.DrawTexture(new Rect(selected.x-1,selected.y-7,2,14),Texture2D.whiteTexture);}
        if(sharedBaseMenu||sharedHistoryMenu)
        {
            var menu=SharedMapMenuRect;GUI.Box(menu,"");GUILayout.BeginArea(new Rect(menu.x+6,menu.y+6,menu.width-12,menu.height-12));sharedMapMenuScroll=GUILayout.BeginScrollView(sharedMapMenuScroll);
            if(sharedBaseMenu)
            {
                foreach(var mode in SharedMapBaseLayers)
                {
                    GUI.enabled=GenerationPreview.Available(world,mode);
                    if(GUILayout.Button(GlobeView.LayerName(mode),GUILayout.Height(28))){layer=preferredLayer=mode;sharedBaseMenu=false;Refresh();}
                }
                GUI.enabled=true;
            }
            else
            {
                if(GUILayout.Button("Societies off",GUILayout.Height(28))){humanOverlayOpacity=0;sharedHistoryMenu=false;ApplyCachedDisplay();}
                foreach(HistoryOverlay mode in Enum.GetValues(typeof(HistoryOverlay)))if(GUILayout.Button(mode==HistoryOverlay.HumanSpecies?"Human species":mode==HistoryOverlay.ReligiousInstitutions?"Religious institutions":mode.ToString(),GUILayout.Height(28)))
                {historyOverlay=mode;humanOverlayOpacity=.8f;sharedHistoryMenu=false;UpdateHumanPalette();ApplyCachedDisplay();}
                GUILayout.Space(6);GUILayout.Label("Societies opacity");float opacity=GUILayout.HorizontalSlider(humanOverlayOpacity,0,1);if(opacity!=humanOverlayOpacity){humanOverlayOpacity=opacity;ApplyCachedDisplay();}
                GUILayout.Label("Base opacity");float background=GUILayout.HorizontalSlider(satelliteOpacity,0,1);if(background!=satelliteOpacity){satelliteOpacity=background;ApplyCachedDisplay();}
            }
            GUILayout.EndScrollView();GUILayout.EndArea();
        }
    }
}
