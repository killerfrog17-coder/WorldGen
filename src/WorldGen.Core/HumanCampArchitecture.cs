using System;

namespace WorldGen.Core
{
    public readonly struct HumanCampStyle
    {
        public readonly CampDesign Design;public readonly CampCover Cover;public readonly bool Available,CarryPoles,StoneFootings;
        public readonly CampWall Wall;public readonly bool FlatRoof,RoofEntry;public readonly int BuildingEra;
        public HumanCampStyle(CampDesign design,CampCover cover,bool available,bool carryPoles,bool stoneFootings=false,CampWall wall=CampWall.Wattle,bool flatRoof=false,bool roofEntry=false,int buildingEra=0){BuildingEra=buildingEra;Design=design;Cover=cover;Available=available;CarryPoles=carryPoles;StoneFootings=stoneFootings;Wall=wall;FlatRoof=flatRoof;RoofEntry=roofEntry;}
    }
    public static class HumanCampArchitecture
    {
        // A shared building tradition is moderated by the actual seasonal
        // climate, vegetation, residence pattern and available techniques.
        public static HumanCampStyle Select(ForagerCulture culture,ForagerDistrict district,HabitatCell habitat,bool[] techniques,int season,bool longStay)
        {
            bool Has(int k)=>k<techniques.Length&&techniques[k];
            double style=Rng.Value(culture.Seed,"camp-building-tradition",culture.Id);
            double cold=habitat.ColdTenthsC/10d,warm=habitat.WarmTenthsC/10d,temperature=season==3?cold:season==1?warm:(cold+warm)*.5;
            bool chilly=temperature<8,hides=Has(6)&&Has(35),mats=Has(36),framed=Has(7)&&(Has(34)||Has(31));
            bool wetland=habitat.Biome==Biome.Freshwater||habitat.Biome==Biome.Peatland||habitat.FloodFractionPermille>100||district.River>.4;
            CampCover cover=chilly&&hides?CampCover.Hide:wetland&&mats?CampCover.Reed:district.Aridity<.4&&hides?CampCover.Hide:district.Canopy>.5&&district.AnnualRainMm>900&&Has(3)?CampCover.Bark:CampCover.Brush;
            // Regional technique, available timber/stone and rainfall retain
            // distinct traditions after metalworking; this is not a global
            // European-building skin attached to a chronological date.
            int era=Has(ForagerDevelopment.MedievalConstruction)?3:Has(ForagerDevelopment.IronForging)?2:Has(ForagerDevelopment.BronzeCasting)?1:0;
            if(longStay&&era>0&&Has(ForagerDevelopment.Joinery))
            {
                bool arid=district.AnnualRainMm<550&&warm>16;
                bool masonry=Has(ForagerDevelopment.Masonry)&&district.Stone>.45&&(district.Wood<.45||style>.65);
                var laterWall=masonry?CampWall.Stone:arid&&Has(ForagerDevelopment.Mudbrick)?CampWall.MudBrick:CampWall.Daub;
                return new HumanCampStyle(CampDesign.FreeformHouse,CampCover.Reed,true,false,masonry||era>=2,laterWall,arid, false,era);
            }
            if(!framed)
            {
                bool stone=district.Stone>.65&&district.Canopy<.2;
                return new HumanCampStyle(stone?CampDesign.StoneWindbreak:CampDesign.Windbreak,cover,stone,false);
            }
            CampDesign design;
            bool dryGround=habitat.FloodFractionPermille<50&&district.River<.65&&district.Aridity<1.4;
            bool stoneFootings=longStay&&Has(ForagerDevelopment.DurableDwellings)&&dryGround&&warm>12&&district.Stone>.65&&district.Wood>.18&&district.Fiber>.15&&district.Water>.25&&
                district.Canopy<.45&&district.Aridity>.25&&district.Aridity<1.2&&district.AnnualRainMm>200&&district.AnnualRainMm<1000&&district.GrowingDays>100&&habitat.Biome!=Biome.Desert&&style<.7;
            if(stoneFootings)design=style<.28?CampDesign.SunkenHouse:style<.5?CampDesign.TimberRoundhouse:CampDesign.TimberOvalHouse;
            else if(longStay&&Has(ForagerDevelopment.DurableDwellings)&&district.Wood>.3&&district.Canopy>.15)
            {
                // Timber and ground moisture decide which durable tradition is
                // practical. A pit dwelling is unsuitable on wet flood ground.
                design=cold<3&&dryGround&&style<.38?CampDesign.SunkenHouse:style>.88?CampDesign.FreeformHouse:style>.65?CampDesign.TimberOvalHouse:CampDesign.TimberRoundhouse;
            }
            else if(chilly&&cover==CampCover.Hide)design=district.Wood>.25&&style>.58?CampDesign.BrushHut:CampDesign.ConicalTent;
            else if(longStay&&district.Canopy>.2)design=style>.6&&(culture.Residence==ForagerResidence.CollectorCamps||culture.Residence==ForagerResidence.AquaticResidence)?CampDesign.LongHut:CampDesign.BrushHut;
            else if(temperature>27&&district.AnnualRainMm<900&&style>.65)design=CampDesign.OpenCanopy;
            else if(district.AnnualRainMm>1200)design=style>.55?CampDesign.BrushHut:CampDesign.RidgeTent;
            else design=style>.75&&district.Canopy>.25?CampDesign.BrushHut:CampDesign.LeanTo;
            bool carry=!stoneFootings&&(district.Wood<.2||district.Canopy<.15);
            if(longStay&&Has(ForagerDevelopment.DurableDwellings)&&Has(ForagerDevelopment.Daub)&&dryGround&&district.Water>.2)
            {
                // Regional technique and climate select walls independently
                // from roofing; wet country retains pitched vegetation roofs.
                bool brick=Has(ForagerDevelopment.Mudbrick)&&district.AnnualRainMm<800&&warm>16&&district.Aridity>.35;
                bool stone=district.Stone>.72&&district.Canopy<.4&&style>.72;
                var wall=stone?CampWall.Stone:brick?CampWall.MudBrick:CampWall.Daub;
                bool flat=brick&&district.AnnualRainMm<550&&style<.6;
                return new HumanCampStyle(flat?CampDesign.FreeformHouse:design==CampDesign.SunkenHouse?CampDesign.TimberRoundhouse:PermanentDwellings.Design(design)?design:CampDesign.TimberRoundhouse,
                    cover==CampCover.Hide?CampCover.Reed:cover,true,false,stoneFootings,wall,flat,flat);
            }
            return new HumanCampStyle(design,cover,true,carry,stoneFootings);
        }
    }
}
