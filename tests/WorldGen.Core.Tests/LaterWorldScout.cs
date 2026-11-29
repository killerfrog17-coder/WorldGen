using System.Text.Json;
using WorldGen.Core;
using WorldGen.Serialization;

static class LaterWorldScout
{
    public static void Run(string input,string output)
    {
        Directory.CreateDirectory(output);var world=WorldFile.ReadFile(input);var state=world.Prehistory;var f=state.Foragers;var history=new Prehistory(world);var life=new HumanLocalLife(world,history);
        var clock=new HumanLifeClock(SimulationTime.Seconds(state),0,60,365.2425/24,.1);var candidates=new List<object>();
        foreach(var c in f.Cohorts.Where(c=>c.Population>=1&&f.Cultures[c.Culture].Residence==ForagerResidence.SettledVillage))
        {
            var projected=ForagerAdoption.Project(f,c);if(ForagerDevelopment.Classify(projected)<ForagerDevelopmentStage.BronzeAge)continue;
            for(int ordinal=0;ordinal<Math.Min(3,history.ForagerBandCount(state,c));ordinal++)
            {
                var group=life.Group(state,clock,c.Id,ordinal);if(group.Band.People<=600)continue;
                double lat=Math.Asin(group.Camp.Position.Z)*180/Math.PI,lon=Math.Atan2(group.Camp.Position.Y,group.Camp.Position.X)*180/Math.PI;
                candidates.Add(new{cohort=c.Id,ordinal,population=group.Band.People,slots=group.Band.HouseholdSlotCount,era=group.Camp.BuildingEra,wall=group.Camp.Wall.ToString(),flat=group.Camp.FlatRoof,regionStage=ForagerDevelopment.Classify(projected).ToString(),lat,lon,admitted=group.Band.People>600||HumanLocalLife.SpatialAdmission(world.Recipe.Seed,group.Band.Id,.1)});
            }
        }
        File.WriteAllText(Path.Combine(output,"town-candidates.json"),JsonSerializer.Serialize(candidates,new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Unmodified regional town candidates: "+candidates.Count);
    }
}
