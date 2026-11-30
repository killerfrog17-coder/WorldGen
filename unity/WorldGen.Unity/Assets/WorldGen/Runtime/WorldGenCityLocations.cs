using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class WorldGenRuntime
{
    sealed class PreparedCityLocation
    {public World World;public long Band,Site;public V Metadata,Position;public CityStreetLayout Layout;}
    World preparedCityWorld;
    readonly Dictionary<long,Task<PreparedCityLocation>> preparedCityLocations=new Dictionary<long,Task<PreparedCityLocation>>();
    bool resolvingCityVisit;
    Task<PreparedCityLocation> PrepareCityLocation(Prehistory.SettlementSite site)
    {
        if(!ReferenceEquals(preparedCityWorld,world)){preparedCityLocations.Clear();preparedCityWorld=world;}
        if(preparedCityLocations.TryGetValue(site.Band,out var existing))return existing;
        PrepareLocalTerrain();var preparing=localTerrainTask;var source=world;var state=world.Prehistory;var history=humans;var token=localTerrainCancellation.Token;double scale=play.Settings.HorizontalScale;
        var clock=new HumanLifeClock(PlayCalendar.Seconds(play,SimulationTime.Seconds(state)),play.SolarDays,play.Settings.RealMinutesPerDay,play.Settings.CalendarDaysPerDay,scale,play.PrimeMeridianLongitude);
        var saved=play.Humans.Camps.FirstOrDefault(c=>c.Group==site.Band&&c.AbandonedCalendarDay<0)?.Copy();var explorer=terrainExplorer;bool hasExplorer=explorer!=null;
        var work=Task.Run(async()=>
        {
            var terrain=await preparing;token.ThrowIfCancellationRequested();var planner=new HumanLocalLife(source,history);var group=planner.Group(state,clock,site.Cohort,site.Ordinal);
            if(group==null||group.Band.People<=600)throw new InvalidOperationException("This city is no longer present at the selected time.");
            var prepared=hasExplorer?explorer.ResolveCityStreets(group.Camp.Id,group.Camp.Position,saved?.Position,saved?.HasCityFoundingOffset==true?(V?)saved.CityFoundingOffset:null):CityStreetLayout.PrepareOnPlanet(terrain,group.Camp.Id,group.Camp.Position,scale,token,saved?.Position,saved?.HasCityFoundingOffset==true?(V?)saved.CityFoundingOffset:null);
            return new PreparedCityLocation{World=source,Band=site.Band,Site=group.Camp.Id,Metadata=group.Camp.Position,Position=prepared.Item1,Layout=prepared.Item2};
        },token);
        // Only a few selected/nearby cities retain full potential street graphs.
        // Their authoritative positions live in the ordinary sparse site state.
        while(preparedCityLocations.Count>=8){var old=preparedCityLocations.FirstOrDefault(p=>p.Value.IsCompleted);if(old.Value==null)break;preparedCityLocations.Remove(old.Key);}
        preparedCityLocations[site.Band]=work;return work;
    }
    void PublishCityLocation(PreparedCityLocation city)
    {
        if(!ReferenceEquals(city.World,world))return;
        var saved=play.Humans.Camps.FirstOrDefault(c=>c.Site==city.Site);
        if(saved==null){saved=new HumanCampMemory{Group=city.Band,Site=city.Site};play.Humans.Camps.Add(saved);}
        saved.Position=city.Position;saved.LastSolarDay=play.SolarDays;saved.HasCityFoundingOffset=true;saved.CityFoundingOffset=city.Layout.CentreOffset;
        if(!ReferenceEquals(sharedSettlementPositionWorld,world)){sharedSettlementPositions.Clear();sharedSettlementPositionWorld=world;}sharedSettlementPositions[city.Band]=city.Position;
        terrainExplorer?.InstallPreparedCity(city.Band,city.Site,city.Metadata,city.Position,city.Layout);
        if(selectedSettlement?.Site?.Band==city.Band)
        {terrainPickedPosition=city.Position;terrainPickedWorld=world;terrainPickedCell=selectedSettlement.Cell;if(SharedWorldMapActive){sharedMapSelection=city.Position;sharedMapHasSelection=true;}}
    }
    void QueueVisibleCityLocation(Prehistory.SettlementSite site)
    {
        // At continental scale the source location is within a marker's broad
        // footprint. Resolve precise visible city destinations at street scale,
        // one worker at a time; never start a planet-wide fine-terrain survey.
        if(!ReferenceEquals(preparedCityWorld,world)){preparedCityLocations.Clear();preparedCityWorld=world;}
        if(site.Population<=600||mapZoom>=.01f||localTerrainTask?.IsCompletedSuccessfully!=true||!ReferenceEquals(localTerrainWorld,world)||preparedCityLocations.ContainsKey(site.Band)||preparedCityLocations.Values.Any(t=>!t.IsCompleted))return;
        if(!SocietyPosition(site.Position,out var screenPoint)||!new Rect(0,52,Screen.width,Screen.height-88).Contains(screenPoint))return;
        StartCoroutine(LocateVisibleCity(site));
    }
    IEnumerator LocateVisibleCity(Prehistory.SettlementSite site)
    {
        var work=PrepareCityLocation(site);while(!work.IsCompleted)yield return null;
        if(work.IsCompletedSuccessfully)PublishCityLocation(work.Result);
    }
    IEnumerator LocateSelectedCity(SettlementMarker marker)
    {
        var work=PrepareCityLocation(marker.Site);while(!work.IsCompleted)yield return null;
        if(work.IsCanceled)yield break;
        if(work.IsFaulted){error="City location: "+work.Exception.GetBaseException().Message;terrainExplorer?.ReportCityVisitFailure(error);yield break;}
        PublishCityLocation(work.Result);
    }
    IEnumerator VisitSharedMapCity(SettlementMarker marker)
    {
        if(resolvingCityVisit)yield break;resolvingCityVisit=true;
        var work=PrepareCityLocation(marker.Site);while(!work.IsCompleted)yield return null;
        resolvingCityVisit=false;
        if(work.IsCanceled)yield break;
        if(work.IsFaulted){error="City visit: "+work.Exception.GetBaseException().Message;terrainExplorer?.ReportCityVisitFailure(error);yield break;}
        if(!ReferenceEquals(work.Result.World,world)||terrainExplorer==null)yield break;
        PublishCityLocation(work.Result);terrainExplorer.TeleportFromSharedMap(work.Result.Position);
    }
    void TeleportSharedSelection()
    {
        if(selectedSettlement?.Site?.Population>600){StartCoroutine(VisitSharedMapCity(selectedSettlement));return;}
        terrainExplorer.TeleportFromSharedMap(sharedMapSelection);
    }
}
