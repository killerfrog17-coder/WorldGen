using System;
using System.Collections.Generic;
using System.Linq;
namespace WorldGen.Core
{
    // Only locally consequential changes are saved. Unvisited camps/people are
    // deterministic projections and do not become permanent global agents.
    [Serializable] public sealed class HumanLocalState
    {
        public List<HumanPersonMemory> People=new List<HumanPersonMemory>();
        public List<HumanCampMemory> Camps=new List<HumanCampMemory>();
        public List<HumanGroupMemory> Groups=new List<HumanGroupMemory>();
        [System.Runtime.Serialization.OptionalField] public List<NpcMemory> Minds=new List<NpcMemory>();
        public HumanLocalState Copy()=>new HumanLocalState{People=People.Select(p=>p.Copy()).ToList(),Camps=Camps.Select(c=>c.Copy()).ToList(),Groups=Groups.Select(g=>g.Copy()).ToList(),Minds=(Minds??new List<NpcMemory>()).Select(m=>m.Copy()).ToList()};
        public void Validate()
        {
            Minds??=new List<NpcMemory>();
            foreach(var memory in Minds){memory?.ValidateDialogue();memory?.ValidateWork();if(memory!=null){memory.Social??=new NpcSocialState();memory.Social.Validate();}}
            if(Minds.Any(m=>m==null||m.Person<=0||m.Recent==null||m.Recent.Count>12||m.Recent.Any(s=>s==null||s.Length>360)||(m.Thought??"").Length>160||(m.Trigger??"").Length>160)||Minds.Select(m=>m.Person).Distinct().Count()!=Minds.Count)throw new ArgumentException("Invalid NPC memories.");
            if(People==null||Camps==null||Groups==null||People.Any(p=>p==null)||Camps.Any(c=>c==null)||Groups.Any(g=>g==null))throw new ArgumentException("Invalid local human records.");
            if(People.Select(p=>p.Person).Distinct().Count()!=People.Count||Camps.Select(c=>c.Site).Distinct().Count()!=Camps.Count||Groups.Select(g=>g.Group).Distinct().Count()!=Groups.Count)throw new ArgumentException("Duplicate local human identity.");
            foreach(var p in People)if(p.Person<=0||!double.IsFinite(p.Health)||p.Health<0||p.Health>100||!double.IsFinite(p.SolarDays)||p.SolarDays<0||!double.IsFinite(p.Position.Length)||p.Position.Length>0&&Math.Abs(p.Position.Length-1)>1e-5)throw new ArgumentException("Invalid local person memory.");
            foreach(var p in People){p.Inventory?.Validate();p.Nutrition?.Validate();p.Phenotype?.Validate();if(!double.IsFinite(p.NextMealSolarDay)||p.NextMealSolarDay<0)throw new ArgumentException("Invalid local meal time.");}
            foreach(var g in Groups){g.Travel?.Validate();g.Community?.Validate();if(!double.IsFinite(g.Trust)||g.Trust< -1||g.Trust>1||!double.IsFinite(g.Fear)||g.Fear<0||g.Fear>1||!double.IsFinite(g.AlarmUntilSolarDay)||!double.IsFinite(g.FireWoodKg)||g.FireWoodKg<0||g.FireWoodKg>1000||!double.IsFinite(g.SuppliesUpdatedSolarDay)||g.SuppliesUpdatedSolarDay< -1||g.FuelContributions<0)throw new ArgumentException("Invalid group relationship/supply memory.");}
            foreach(var c in Camps){if(c.Objects==null||c.ProjectedObjectIds==null||c.ProjectedObjectIds.Any(string.IsNullOrEmpty)||c.ProjectedObjectIds.Distinct().Count()!=c.ProjectedObjectIds.Count||!double.IsFinite(c.LastSolarDay)||!double.IsFinite(c.AbandonedCalendarDay)||c.AbandonedCalendarDay< -1||!double.IsFinite(c.LastDecayCalendarDay)||c.LastDecayCalendarDay< -1||c.HasCityFoundingOffset&&(!double.IsFinite(c.CityFoundingOffset.Length)||c.CityFoundingOffset.Length>10000)||!double.IsFinite(c.Position.Length)||Math.Abs(c.Position.Length-1)>1e-5)throw new ArgumentException("Invalid visited camp.");new CampState{Objects=c.Objects}.Validate();}
        }
    }
    [Serializable] public sealed class HumanPersonMemory
    {
        public long Person,Group;public double Health=100,SolarDays;public bool Dead;public V Position;public BleedingState Bleeding;
        [System.Runtime.Serialization.OptionalField] public ForagerPersonRecord OfficeholderDeath;
        [System.Runtime.Serialization.OptionalField] public long OfficeholderDeathSeconds,OfficeholderPolitySerial;
        [System.Runtime.Serialization.OptionalField] public int OfficeholderPolity;
        [System.Runtime.Serialization.OptionalField] public bool OfficeholderDeathApplied;
        [System.Runtime.Serialization.OptionalField] public long Caregiver;
        [System.Runtime.Serialization.OptionalField] public PlayerInventory Inventory;
        [System.Runtime.Serialization.OptionalField] public PlayerSurvival Nutrition;
        [System.Runtime.Serialization.OptionalField] public double NextMealSolarDay;
        public HumanPhenotype Phenotype;public HumanGrooming Grooming;
        public HumanPersonMemory Copy(){var p=(HumanPersonMemory)MemberwiseClone();p.Bleeding=Bleeding?.Copy();p.Inventory=Inventory?.Copy();p.Nutrition=Nutrition?.Copy();p.Phenotype=Phenotype?.Copy();p.Grooming=Grooming?.Copy();p.OfficeholderDeath=OfficeholderDeath?.Copy();return p;}
    }
    [Serializable] public sealed class HumanCampMemory
    {
        public long Site,Group;public V Position;public double LastSolarDay,AbandonedCalendarDay=-1;public bool Disturbed;
        [System.Runtime.Serialization.OptionalField] public double LastDecayCalendarDay=-1;
        [System.Runtime.Serialization.OptionalField] public bool HasCityFoundingOffset;
        [System.Runtime.Serialization.OptionalField] public V CityFoundingOffset;
        public List<CampObject> Objects=new List<CampObject>();
        // Only encountered city pages are recorded. An absent known object is
        // an actual removal, so revisiting cannot regenerate its materials.
        public List<string> ProjectedObjectIds=new List<string>();
        public HumanCampMemory Copy(){var c=(HumanCampMemory)MemberwiseClone();c.Objects=Objects.Select(o=>o.Copy()).ToList();c.ProjectedObjectIds=new List<string>(ProjectedObjectIds);return c;}
    }
    [Serializable] public sealed class HumanGroupMemory
    {
        public long Group;public double Trust,Fear,AlarmUntilSolarDay,LastSolarDay;public V ThreatPosition;
        public double FireWoodKg,SuppliesUpdatedSolarDay=-1;public int FuelContributions;
        [System.Runtime.Serialization.OptionalField] public NpcCommunityState Community;
        [System.Runtime.Serialization.OptionalField] public NpcCampTravel Travel;
        public HumanGroupMemory Copy(){var copy=(HumanGroupMemory)MemberwiseClone();copy.Community=Community?.Copy();copy.Travel=Travel?.Copy();return copy;}
    }
}
