using System;

namespace WorldGen.Core
{
    /// <summary>Inset edges reuse the existing knife, spear and dart systems.
    /// All bladelets and securing material are physical recipe ingredients.</summary>
    public static class MesolithicCrafting
    {
        public const string BladeletRecipe="microlith-bladelet",PointRecipe="inset-bone-point",KnifeRecipe="inset-knife";
        static CraftMaterialNeed Securing()=>new CraftMaterialNeed(1,PossessionKind.Cordage,PossessionKind.RawhideStrips,PossessionKind.SinewCord,PossessionKind.CompoundAdhesive);
        public static readonly PortableRecipe[] Recipes={
            new PortableRecipe{Id=BladeletRecipe,Name="Retouch a backed microlith bladelet",Output=PossessionKind.Microlith,
                Primary=new[]{PossessionKind.StoneFlake,PossessionKind.StoneBlade},Materials=Array.Empty<CraftMaterialNeed>(),
                Tools=new[]{CraftCapability.Strike},WorkSeconds=240,Yield=.65,MinMassKg=.004},
            new PortableRecipe{Id=PointRecipe,Name="Slot a bone point and secure microlith insets",Output=PossessionKind.CompositePoint,
                Primary=new[]{PossessionKind.BonePoint},Materials=new[]{new CraftMaterialNeed(2,PossessionKind.Microlith),Securing()},
                Tools=new[]{CraftCapability.Cut},WorkSeconds=540,Yield=.9},
            new PortableRecipe{Id=KnifeRecipe,Name="Slot a handle and secure a microlith cutting edge",Output=PossessionKind.HaftedKnife,
                Primary=new[]{PossessionKind.WoodHandle},Materials=new[]{new CraftMaterialNeed(3,PossessionKind.Microlith),Securing()},
                Tools=new[]{CraftCapability.Cut},WorkSeconds=540,Yield=.9,SoundWood=true}
        };
    }
}
