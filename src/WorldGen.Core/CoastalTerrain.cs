using System;

namespace WorldGen.Core
{
    /// <summary>Continuous, metre-addressed shore profiles over the existing ocean
    /// connection. Sediment-rich shelves, pocket beaches and rocky headlands share
    /// the same terrain/water datum. No independent beach ribbons or water planes.</summary>
    public static class CoastalTerrain
    {
        static readonly V[] sandColours={new V(.77,.72,.61),new V(.24,.25,.24),new V(.76,.58,.37),
            new V(.86,.83,.72),new V(.57,.53,.44),new V(.49,.50,.48)};
        static double Smooth(double a,double b,double value)=>RiverscapeKernel.Smooth((value-a)/(b-a));
        public static double ShoreMud(GroundProfile ground)=>D.Clamp(
            Smooth(.18,.42,ground.Clay)*(1-Smooth(.30,.65,ground.Drainage))
            +.6*Smooth(.06,.15,ground.Organic)*(1-Smooth(.35,.70,ground.Drainage)));
        public static double Deposition(V metres,int seed,double relief,double sediment,double hardness)
        {
            // Relief here is the inherited hill/mountain amplitude, not the
            // observed beach-face slope. The old 25..200m range classified
            // almost every ordinary lowland shore as a resistant headland.
            double rocky=Smooth(60,650,relief)*(.25+.75*D.Clamp(hardness));
            double shelter=Smooth(.52,.78,.5+.5*SphereNoise.Sample(metres,seed^0x382b7,1/2100d));
            return Math.Max((1-rocky)*(.35+.65*D.Clamp(sediment)),.75*D.Clamp(sediment)*shelter);
        }
        public static double BeachBand(GroundProfile ground,double elevation,double ocean,double exposedBedrock=0)
            =>(1-Smooth(2,7,elevation))*Smooth(0,.04,ocean)*(1-ShoreMud(ground))*(1-Smooth(.20,.45,ground.Gravel))*(1-D.Clamp(exposedBedrock));
        public static GroundProfile ShoreGround(GroundProfile ground,double elevation,double ocean,double exposedBedrock=0)
        {
            double beach=BeachBand(ground,elevation,ocean,exposedBedrock);
            ground.Sand=ground.Sand*(1-beach)+.94*beach;ground.Clay*=1-beach;
            ground.Silt=Math.Max(0,1-ground.Sand-ground.Clay);ground.Organic*=1-.98*beach;
            ground.SandColor=ground.SandColor*(1-beach)+SandColour(ground)*beach;
            return ground;
        }
        // A monotone profile with a shallow submerged/emersed rock platform,
        // a steeper scarp, and an unchanged upper coast. No displaced water mesh.
        public static double PlatformProfile(double height)
            =>height*(1-.98*Smooth(-20,-2,height)*(1-Smooth(80,180,height)));
        public static double Shape(V metres,int seed,double height,double seaWeight,double relief,double sediment,double hardness)
            =>Shape(metres,seed,height,seaWeight,relief,sediment,hardness,out _);
        public static double Shape(V metres,int seed,double height,double seaWeight,double relief,double sediment,double hardness,out double exposure)
        {
            exposure=0;
            // All-land root faces have zero sea weight at their boundary too.
            // A hard "coastal triangle" gate would split neighbouring tiles.
            double seaAdmission=Smooth(0,.025,seaWeight);
            if(seaAdmission<=0||Math.Abs(height)>=260)return height;
            double admission=seaAdmission*(1-Smooth(55,180,Math.Abs(height)));
            double rocky=Smooth(60,650,relief)*(.25+.75*D.Clamp(hardness));
            double deposits=Deposition(metres,seed,relief,sediment,hardness);
            // The inherited terrain, inlets and river mouths define the actual
            // coastline. Adding +/-37m of short-wave noise to every low shore
            // turned entire flat coastal plains into speckled land/water.
            // Vary the profile instead: it keeps the zero contour while giving
            // adjoining beaches/headlands coherent differences in slope.
            double profile=.28*SphereNoise.Sample(metres,seed^0x71c49,1/1400d)
                +.07*SphereNoise.Sample(metres,seed^0x4b917,1/280d);
            double h=height*(1+profile*(1-Smooth(35,100,Math.Abs(height))));
            // A beach face is a narrow elevation band, not all terrain below
            // 70m compressed into the sand material's seven-metre band.
            double beachBand=Math.Max(0,1-Math.Abs(h)/12);
            h/=1+3*deposits*beachBand*beachBand;
            double cliffBand=Math.Max(0,1-Math.Abs(h)/100);
            h+=h*rocky*2.4*cliffBand*cliffBand;
            // Intermittent bars on shallow depositional shelves, not a second
            // coastline around every island. Most bars remain submerged.
            double barProvince=Smooth(.58,.8,.5+.5*SphereNoise.Sample(metres,seed^0x762b1,1/3100d));
            double bar=Math.Exp(-Math.Pow((h+2.5)/1.8,2))*3.8*deposits*barProvince;
            double platform=0;
            if(rocky>.12&&deposits<.75)
            {
                // A broad proxy for long-term wave exposure, not the current
                // weather: continuous regional stretches, not a platform on
                // every coast or a fresh random decision at each query.
                double waves=Smooth(.38,.70,.5+.5*SphereNoise.Sample(metres,seed^0x6b175,1/3600d));
                platform=Smooth(.12,.55,rocky*(1-Smooth(.30,.75,deposits))*waves);
                bar*=1-platform;
            }
            double result=height+(h+bar-height)*admission;
            // Erosion of a high rock coast needs a wider inherited height band
            // than the depositional beach profile. Otherwise the supposed bench
            // is only centimetres wide on a steep headland. The upper transition
            // remains monotone, without adding a rim or a disconnected shelf.
            double erosion=seaAdmission*platform*(1-Smooth(180,260,Math.Abs(height)));
            result+=(PlatformProfile(result)-result)*erosion;
            exposure=erosion*Smooth(-8,-.2,result)*(1-Smooth(35,75,result));
            return result;
        }

        public static V SandColour(GroundProfile ground)
        {
            double sum=0;V colour=default;
            // Sand is a grain size: basaltic black, quartz/feldspar cream,
            // iron-stained sandstone and pale carbonate beaches differ.
            for(int i=0;i<6;i++){double w=ground.RockWeight(i);colour+=sandColours[i]*w;sum+=w;}
            return sum>1e-6?colour/sum:ground.SandColor;
        }
    }
}
