using System;

namespace WorldGen.Core
{
    public enum CopperOccurrenceKind { None,GreenOre,NativeCopper }
    public readonly struct CopperOccurrence
    {
        public readonly CopperOccurrenceKind Kind;
        public readonly double BodyKg,CopperKg;
        public bool Present=>Kind!=CopperOccurrenceKind.None;
        public double Grade=>BodyKg>0?CopperKg/BodyKg:0;
        public double RecoveredKg=>Kind==CopperOccurrenceKind.NativeCopper?CopperKg:BodyKg;
        public CopperOccurrence(CopperOccurrenceKind kind,double bodyKg,double copperKg){Kind=kind;BodyKg=bodyKg;CopperKg=copperKg;}
    }
    // Illustrative surface mineralization within the existing regional copper
    // provinces. The finite source is an existing loose rock and its NaturalId,
    // not a second regenerating deposit or global individual-resource ledger.
    public static class CopperOccurrences
    {
        // Existing tool-stone encodings occupy100..132. These two bounded
        // ranges retain the host and shape, stay within inventory's1000 limit,
        // and add multiples of3 so existing mesh shape selection is unchanged.
        const int OreOffset=300,NativeOffset=600;
        public static CopperOccurrenceKind Kind(int variant)=>variant>=400&&variant<433?CopperOccurrenceKind.GreenOre:variant>=700&&variant<733?CopperOccurrenceKind.NativeCopper:CopperOccurrenceKind.None;
        public static int HostVariant(int variant)=>Kind(variant)==CopperOccurrenceKind.GreenOre?variant-OreOffset:Kind(variant)==CopperOccurrenceKind.NativeCopper?variant-NativeOffset:variant;
        static double Unit(ulong id,uint salt)=>Rng.Mix(unchecked((uint)id^Rng.Mix((uint)(id>>32))^salt))/4294967296d;
        public static int MarkVariant(int hostVariant,GroundProfile ground,V position,int seed,ulong naturalId,double radiusM)
        {
            if(Kind(hostVariant)!=CopperOccurrenceKind.None)return hostVariant;
            if(naturalId==0||!double.IsFinite(radiusM)||radiusM<=0)return hostVariant;
            var material=ToolStone.Material(hostVariant);var family=ToolStone.Family(hostVariant);
            // A mineral province in mixed soil does not turn an unrelated
            // granite/chert pebble into ore. Native copper uses basalt hosts;
            // green oxidized ore also occurs in carbonate/sandstone/metamorphic hosts.
            if(family!=ground.Bedrock||family==RockFamily.Granite||family==RockFamily.Mudstone||material==ToolStoneMaterial.Chert||material==ToolStoneMaterial.Quartzite)return hostVariant;
            ForagerProduction.CopperPotential(ground,position,seed,out double native,out double ore);
            if(native<=.025&&ore<=.025)return hostVariant;
            double vein=.5+.5*SphereNoise.Sample(position*radiusM,seed^0x761ca,.006);
            // Preserve actual canonical shape exactly, including legacy family
            // variants. Encode() starts at100, whose remainder is1.
            int host=ToolStone.Encode(material,hostVariant>=100?(hostVariant-100)%3:hostVariant%3);
            if(family==RockFamily.Basalt&&native>.025&&vein>.62&&Unit(naturalId,0x7125ac4d)<.025+.13*native)return host+NativeOffset;
            if(ore>.025&&vein>.53&&Unit(naturalId,0xf385bc71)<.08+.3*ore)return host+OreOffset;
            return hostVariant;
        }
        public static double BodyMassKg(ScatterInstance source)=>Math.Max(.025,source.WidthM*source.WidthM*.86*source.HeightM*Math.PI/6*2600);
        public static CopperOccurrence Describe(ScatterInstance source)
        {
            var kind=Kind(source.Variant);
            if(source.Kind!=ScatterKind.Stone||kind==CopperOccurrenceKind.None||source.Id==0||!double.IsFinite(source.WidthM)||!double.IsFinite(source.HeightM)||source.WidthM<=0||source.HeightM<=0)return default;
            double body=BodyMassKg(source),quality=Unit(source.Id,0x68bd32a1);
            if(!double.IsFinite(body))return default;
            double copper=kind==CopperOccurrenceKind.NativeCopper?Math.Min(.25,body*(.004+.028*quality*quality)):body*(.035+.265*quality*quality);
            return new CopperOccurrence(kind,body,copper);
        }
        public static Possession Create(ScatterInstance source)
        {
            var occurrence=Describe(source);if(!occurrence.Present)return null;
            bool native=occurrence.Kind==CopperOccurrenceKind.NativeCopper;
            var item=PortableTechnology.Create(native?PossessionKind.CopperMetal:PossessionKind.CopperOre,source.Position);
            item.Id="rock-"+source.Id.ToString("x16");item.NaturalId=source.Id;item.Variant=source.Variant;item.MassKg=occurrence.RecoveredKg;
            item.Copper=new CopperPiece{CopperKg=occurrence.CopperKg,Ore=!native};
            if(native)
            {
                // Hand-selected free copper is only the finite metallic part;
                // the rest of this one loose host is discarded as gangue.
                double side=Math.Pow(item.MassKg/8960,1d/3);item.WidthM=side*1.25;item.HeightM=side*.8;item.DepthM=side;
                item.Tint=new V(.76,.36,.18);
            }
            else {item.WidthM=source.WidthM;item.HeightM=source.HeightM;item.DepthM=source.WidthM*.86;item.Tint=source.Color;}
            item.CellsWide=Math.Max(1,(int)Math.Ceiling(item.WidthM/.1));item.CellsHigh=Math.Max(1,(int)Math.Ceiling(item.HeightM/.1));
            item.Copper.Validate(item.MassKg);return item;
        }
    }
}
