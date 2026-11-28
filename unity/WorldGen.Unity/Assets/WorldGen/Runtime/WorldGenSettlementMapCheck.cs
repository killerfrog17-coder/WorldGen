using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class WorldGenRuntime
{
    IEnumerator CheckRegionalSettlementMap()
    {
        string output=Argument("--worldgen-output","");Directory.CreateDirectory(output);AudioListener.volume=0;
        QualitySettings.vSyncCount=0;Application.targetFrameRate=60;
        var report=new List<string>();
        void Check(bool ok,string text){if(!ok){report.Add("FAIL "+text);File.WriteAllLines(Path.Combine(output,"checks.txt"),report);Debug.LogError(text);Application.Quit(1);throw new InvalidOperationException(text);}report.Add("PASS "+text);}
        IEnumerator Shot(string name){for(int i=0;i<5;i++)yield return new WaitForEndOfFrame();var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());Destroy(image);}
        double deadline=Time.realtimeSinceStartupAsDouble+180;
        while((Busy||humans==null||!worldReady)&&error.Length==0&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
        Check(worldReady&&!Busy&&humans!=null&&Prehistory.Foraging(world.Prehistory),"Ordinary saved regional history and terrain map load");
        screen="Simulation";humanPlaying=false;simulationPaused=false;atlasOpen=false;saveDialog=false;peoplesOpen=chronicleOpen=detailsOpen=false;
        SetProjection(Projection.Map);historyOverlay=HistoryOverlay.Civilizations;satelliteOpacity=0;humanOverlayOpacity=1;gridSpacing=0;showRivers=true;UpdateHumanPalette();
        deadline=Time.realtimeSinceStartupAsDouble+60;
        while((cachedSettlementMarkers.Length!=5||cachedSettlementMarkers[2].Length==0)&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
        Check(cachedSettlementMarkers.Length==5&&cachedSettlementMarkers[2].Length>0,"Live regional map publishes permanent settlements instead of clearing them");
        var mark=cachedSettlementMarkers[1].OrderByDescending(m=>ForagerDevelopment.Classify(humans.ForagerProjectedCohort(world.Prehistory,m.Site.Cohort))).ThenByDescending(m=>m.Population).First();
        var site=mark.Site;var local=humans.ForagerBand(world.Prehistory,site.Cohort,site.Ordinal);
        Check(local.Id==site.Band&&local.Name==mark.Name&&local.People==mark.Population&&(local.Home-site.Position).Length<1e-12,"Rendered marker matches the actual local village query");
        var point=site.Position;centerLongitude=(float)(Math.Atan2(point.Y,point.X)*180/Math.PI);mapPan=new Vector3(0,(float)(Math.Asin(point.Z)*2/Math.PI),0);mapZoom=.65f;settlementMarkerMode=SettlementMarkerMode.CapitalsOnly;ApplyCachedDisplay();
        yield return Shot("01-settlement-overview");
        Check(SocietyPosition(point,out var pixel),"Settlement home projects inside the actual map viewport");
        Check(WorldEraView.Label(world.Prehistory)!="Paleolithic","World heading advances beyond Paleolithic for the developed history");
        SelectMapSettlement(mark);mapZoom=.025f;mapPan.y=(float)(Math.Asin(point.Z)*2/Math.PI);settlementMarkerMode=SettlementMarkerMode.All;ApplyCachedDisplay();
        Check((terrainPickedPosition-site.Position).Length<1e-12&&terrainPickedCell==site.Cell,"Village selection retains its actual home as the play-entry location");
        var card=CurrentSelectionCard();Check(card.Title==mark.Name&&card.Facts.Any(f=>f.Label=="Village population"&&f.Value==mark.Population.ToString("N0")),"Map selection panel displays this specific village and population");
        yield return Shot("02-village-details");
        var viewportCenter=cameraView.pixelRect.center;viewportCenter.y=Screen.height-viewportCenter.y;
        Check(SocietyPosition(point,out var detailPixel)&&Vector2.Distance(detailPixel,viewportCenter)<2,"Detailed capture centers the selected village inside the actual camera viewport");
        simulationPaused=true;yield return Shot("03-paused-settlements");
        Check(cachedSettlementMarkers[2].Length>0,"Pausing retains the settlement display and data");
        File.WriteAllText(Path.Combine(output,"receipt.txt"),"Era: "+WorldEraView.Label(world.Prehistory)+"\nYear: "+world.Prehistory.Years+"\nSettlements: "+cachedSettlementMarkers[2].Length+"\nOverview markers: "+cachedSettlementMarkers[1].Length+"\nVillage: "+mark.Name+"\nPopulation: "+mark.Population+"\nCohort/ordinal: "+site.Cohort+"/"+site.Ordinal+"\nBand: "+site.Band+"\nFunctional map/UI review capped60; not an isolated FPS measurement.\n");
        File.WriteAllLines(Path.Combine(output,"checks.txt"),report);Application.Quit(0);
    }
}
