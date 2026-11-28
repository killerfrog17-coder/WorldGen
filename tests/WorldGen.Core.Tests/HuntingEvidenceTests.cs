using WorldGen.Core;
using WorldGen.Serialization;

static class HuntingEvidenceTests
{
    public static void Run(Action<bool,string> check)
    {
        const double radius=637100;
        V start=new V(1,0,0),end=new V(1,20/radius,0).Unit;
        var oblique=new V(.81,.22,.54).Unit;var east=V.Cross(new V(0,0,1),oblique).Unit;
        foreach(double planet in new[]{637100d,6371000d})foreach(double metres in new[]{.02,.1})
        {
            var step=(oblique+east*(metres/planet)).Unit;
            check(HuntingEvidence.Tangent(step,HuntingEvidence.TravelDirection(step,oblique,step,planet)),"Centimetre-scale accepted movement keeps a valid tangent at planet radius "+planet+".");
        }
        var group=new WildlifeGroup{Id=51,Species="red-deer",Home=start,Position=end,Goal=start,Members=4};
        check(HuntingEvidence.RecordPassage(group,start,end,1,2,-400,-395,radius),"An accepted ground move retains its actual endpoints and separate clocks.");
        var segment=group.Passages[0];
        check(!HuntingEvidence.RecordPassage(group,end,end,2,3,-395,-390,radius),"Standing groups do not invent passage segments.");
        check(!HuntingEvidence.RecordPassage(group,start,new V(1,500/radius,0).Unit,2,3,0,1,radius),"Teleport-sized moves do not create connecting trails.");
        check(!HuntingEvidence.RecordPassage(group,start,end,2,3,0,1,radius,false),"Rejected or non-ground moves do not create trails.");
        check(HuntingEvidence.TrySamplePassage(group,segment,1,4,radius,TrackSubstrate.Mud,.9,.12,out var track),"An accepted coarse passage yields a deterministic nearby sign.");
        group.Goal=new V(0,1,0);group.Position=new V(0,0,1);
        check(HuntingEvidence.TrySamplePassage(group,segment,1,4,radius,TrackSubstrate.Mud,.9,.12,out var repeated)&&repeated.Id==track.Id&&(repeated.Position-track.Position).Length==0&&repeated.CreatedDays==track.CreatedDays,"Passage clues ignore later goals and positions.");
        check(track.SourceId==0&&track.GroupId==group.Id&&track.CreatedDays>1&&track.CreatedDays<2&&track.WeatherDays<0&&HuntingEvidence.Tangent(track.Position,track.Direction),"A coarse sign names its group without inventing an individual and saves a planet tangent.");
        check(HuntingEvidence.SampleId(group.Id,segment.Sequence,0)!=track.Id&&HuntingEvidence.SampleId(group.Id+1,segment.Sequence,1)!=track.Id,"Distance ordinal and group provenance distinguish sampled identities.");
        var state=new WildlifeState();HuntingEvidence.AddTrack(state,track);state.Groups.Add(group);
        ulong firstId=HuntingEvidence.NextTrackId(state,77);
        var blood=new BloodSign{SourceId=77,Species="red-deer",Position=track.Position,Direction=track.Direction,SizeM=.1,CreatedDays=1,WeatherDays=-400,CaveSystemId=91,CaveFloorElevationM=-12};
        state.BloodSigns.Add(blood);state.Validate();
        var loaded=WorldJson.Read<WildlifeState>(WorldJson.Write(state));loaded.Validate();var copy=loaded.Copy();
        check(loaded.Tracks[0].Id==track.Id&&loaded.Groups[0].Passages[0].StartWeatherDays==segment.StartWeatherDays&&loaded.BloodSigns[0].CaveFloorElevationM==-12,"Current-session JSON preserves evidence, immutable passages, negative weather dates and cave elevation.");
        check(HuntingEvidence.NextTrackId(loaded,77)!=firstId,"Saved track sequence prevents detailed sign ID reuse after streaming/reload.");
        check(copy.Tracks!=loaded.Tracks&&copy.Tracks[0]!=loaded.Tracks[0]&&copy.Groups[0].Passages!=loaded.Groups[0].Passages&&copy.Groups[0].Passages[0]!=loaded.Groups[0].Passages[0]&&copy.BloodSigns[0]!=loaded.BloodSigns[0],"Copied local state owns independent evidence and passage records.");
        foreach(var p in new[]{("wolf",TrackFootShape.Paw),("mongoose",TrackFootShape.Paw),("red-deer",TrackFootShape.SplitHoof),("wild-horse",TrackFootShape.SolidHoof),("goose",TrackFootShape.Bird),("cassowary",TrackFootShape.Bird),("hare",TrackFootShape.HoppingFoot),("wombat",TrackFootShape.Paw),("sea-lion",TrackFootShape.None),("flying-fox",TrackFootShape.None),("elephant",TrackFootShape.RoundPad),("hippopotamus",TrackFootShape.RoundPad),("rhinoceros",TrackFootShape.RoundPad)})
            check(HuntingEvidence.ClassifyFoot(p.Item1)==p.Item2,"Footprint classification matches "+p.Item1+".");
        check(HuntingEvidence.InitialStrength(TrackSubstrate.Mud,.65)>HuntingEvidence.InitialStrength(TrackSubstrate.Gravel,.65)&&HuntingEvidence.InitialStrength(TrackSubstrate.Rock,.5)==0,"Soft ground admits clearer footprints and bare rock no imprint.");
        check(HuntingEvidence.InitialStrength(TrackSubstrate.Sand,.5,swimming:true)==0&&HuntingEvidence.InitialStrength(TrackSubstrate.Snow,.5,flying:true)==0,"Swimming and airborne actors leave no dry-ground prints.");
        check(HuntingEvidence.SubstrateAt(new GroundSurface{Rock=1},2,.2)==TrackSubstrate.Snow&&HuntingEvidence.SubstrateAt(new GroundSurface{Soil=1},0,.8)==TrackSubstrate.Mud,"Snow overlay and wet soil use the shared substrate rather than bedrock alone.");
        check(HuntingEvidence.SubstrateAt(new GroundSurface{Salt=1},0,.2)==TrackSubstrate.SaltCrust&&HuntingEvidence.InitialStrength(TrackSubstrate.SaltCrust,.2)>0,"Fragile dry salt crust can retain disturbed footprints rather than behaving as bare rock.");
        check(HuntingEvidence.SubstrateAt(new GroundSurface{Salt=1},0,.7)==TrackSubstrate.Mud,"Wet saline surfaces expose a stronger mud imprint.");
        double fresh=HuntingEvidence.Visibility(track,track.CreatedDays,0,0);
        check(fresh>HuntingEvidence.Visibility(track,track.CreatedDays+2,0,0)&&HuntingEvidence.Visibility(track,track.CreatedDays+7,0,0)==0,"Solar age fades tracks to a bounded lifetime.");
        check(HuntingEvidence.Visibility(track,track.CreatedDays-.01,0,0)==0,"A clue is absent before its creation time.");
        check(HuntingEvidence.Visibility(track,track.CreatedDays,20,0)<fresh*.25&&HuntingEvidence.Visibility(track,track.CreatedDays,0,5)<fresh*.05,"Rain washout and new snowfall obscure existing evidence.");
        var sand=track.Copy();sand.Substrate=TrackSubstrate.Sand;
        check(HuntingEvidence.Visibility(sand,sand.CreatedDays,0,0,20)<HuntingEvidence.Visibility(track,track.CreatedDays,0,0,20),"Wind exposure erases loose sand tracks faster than mud marks.");
        check(HuntingEvidence.Visibility(blood,1,10,0)<HuntingEvidence.Visibility(blood,1,0,0)&&HuntingEvidence.Visibility(blood,4,0,0)==0,"Blood fades and washes out within its solar lifetime.");
        var other=blood.Copy();check(HuntingEvidence.CanPool(blood,other,radius),"Nearby blood from one known source can pool.");
        other.SourceId++;check(!HuntingEvidence.CanPool(blood,other,radius),"Different individuals cannot share one pooled provenance record.");other=blood.Copy();other.CaveSystemId++;
        check(!HuntingEvidence.CanPool(blood,other,radius),"Blood in different underground spaces cannot pool.");other=blood.Copy();other.Species="wolf";
        check(!HuntingEvidence.CanPool(blood,other,radius),"Different species cannot pool.");other=blood.Copy();other.CaveFloorElevationM+=3;
        check(!HuntingEvidence.CanPool(blood,other,radius),"Stacked cave floors do not share a ground pool.");
        var anonymous=new BloodSign{Position=start,SizeM=.1};anonymous.Validate();check(!HuntingEvidence.CanPool(anonymous,anonymous,radius),"Anonymous blood never acquires another source by pooling.");
        void Reject(Action action,string label){try{action();check(false,label);}catch(ArgumentException){check(true,label);}}
        var invalid=track.Copy();invalid.Direction=invalid.Position;Reject(invalid.Validate,"Radial track direction is rejected.");invalid=track.Copy();invalid.Strength=double.NaN;Reject(invalid.Validate,"Nonfinite sign strength is rejected.");
        var badBlood=blood.Copy();badBlood.WeatherDays=double.NaN;Reject(badBlood.Validate,"Nonfinite blood weather date is rejected.");
        var duplicate=state.Copy();duplicate.Tracks.Add(track.Copy());Reject(duplicate.Validate,"Duplicate retained track identities are rejected.");
        var bounded=new WildlifeState();for(int i=0;i<HuntingEvidence.TrackCapacity;i++){var t=track.Copy();t.Id=(ulong)i+1;t.CreatedDays=i;bounded.Tracks.Add(t);}
        var recent=track.Copy();recent.Id=99999;recent.CreatedDays=99999;
        check(HuntingEvidence.AddTrack(bounded,recent)&&bounded.Tracks.Count==HuntingEvidence.TrackCapacity&&bounded.Tracks[0].Id==99999&&bounded.TrackWriteIndex==1,"Track ring replaces its oldest chronological slot in bounded constant work.");
        var ring=WorldJson.Read<WildlifeState>(WorldJson.Write(bounded));var nextMark=recent.Copy();nextMark.Id++;HuntingEvidence.AddTrack(ring,nextMark);
        check(ring.Tracks[1].Id==nextMark.Id&&ring.TrackWriteIndex==2&&bounded.Copy().TrackWriteIndex==1,"The ring write cursor saves and copies without restarting replacement.");
        bounded.Tracks.Add(track.Copy());Reject(bounded.Validate,"Oversized retained evidence is rejected.");
        var history=new WildlifeGroup{Id=60,Species="wolf",Home=start,Position=start,Goal=end};
        for(int i=0;i<25;i++)HuntingEvidence.RecordPassage(history,start,end,i+1,i+2,i*100,i*100+50,radius);
        history.Validate();check(history.Passages.Count==HuntingEvidence.PassageCapacity&&history.PassageSequence==25&&history.Passages[0].Sequence==10,"Bounded accepted history retains recent immutable segments and monotonic sequence.");
        Reject(()=>HuntingEvidence.Visibility(track,2,double.NaN,0),"Nonfinite weather exposure is rejected.");
    }
}
