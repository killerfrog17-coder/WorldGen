#ifndef WORLDGEN_SEASONAL_FOLIAGE_INCLUDED
#define WORLDGEN_SEASONAL_FOLIAGE_INCLUDED
#include "WorldGenSurfaceWeather.hlsl"
// Actual catalogue habit: per-instance for nearby trees, per-batch for forest
// packets. Shared prototype anatomy never decides whether leaves are shed.
float _TreeLeafHabit,_TreeSeasonSeed;
float WorldGenPackedTreeHabit(float packed){return packed>.5?clamp(round(packed)-1,0,2):0;}
float WorldGenSeasonalLeafAmount(float habit)
{
    return habit<.5?1:habit<1.5?_WorldGenSeason.x:1-.88*saturate(_WorldGenSeasonDryness);
}
float WorldGenSeasonalLeafNoise(float3 local)
{
    float3 cell=floor(local*42);
    return frac(sin(dot(cell,float3(127.1,311.7,74.7))+_TreeSeasonSeed*63.31)*43758.5453);
}
half WorldGenBakedLeafMask(half3 colour)
{
    // Existing prepared atlases have no material channel. Classify their
    // original green pigments BEFORE autumn tint. Visibility needs a binary
    // material choice: a fractional foliage mask caps winter leaf loss and
    // leaves far crowns green even when near geometry is completely bare.
    // The low positive margin keeps neutral/brown wood; summer alpha, atlas
    // coverage and all view/LOD paths are unchanged.
    half strongest=max(.008,max(colour.r,max(colour.g,colour.b)));
    return step(.02,(colour.g-max(colour.r,colour.b))/strongest);
}
half3 WorldGenAutumnLeafColour(half3 colour,float habit)
{
    half autumn=habit<.5?0:habit<1.5?_WorldGenSeason.y:_WorldGenSeasonDryness*.60;
    half variation=frac(sin(_TreeSeasonSeed*17.13)*313.17);
    half3 pigment=lerp(half3(.55,.105,.018),half3(.59,.35,.035),variation);
    half light=dot(colour,half3(.2126,.7152,.0722));
    return lerp(colour,pigment*(light*2.1),saturate(autumn));
}
void WorldGenSeasonalLeafClip(float3 local,half foliage,float habit)
{
    half loss=(1-WorldGenSeasonalLeafAmount(habit))*foliage;
    if(loss>.001)clip(WorldGenSeasonalLeafNoise(local)-loss);
}
half3 WorldGenSeasonalTreeColour(half3 colour,half foliage,float habit)
{
    return lerp(colour,WorldGenAutumnLeafColour(colour,habit),foliage);
}
void WorldGenSeasonalLeafClip(float3 local,half foliage){WorldGenSeasonalLeafClip(local,foliage,_TreeLeafHabit);}
half3 WorldGenSeasonalTreeColour(half3 colour,half foliage){return WorldGenSeasonalTreeColour(colour,foliage,_TreeLeafHabit);}
half3 WorldGenSeasonalGrassColour(half3 colour)
{
    half dormant=saturate(max(_WorldGenSeason.w,_WorldGenSeasonDryness*.7));
    half light=dot(colour,half3(.2126,.7152,.0722));
    return lerp(colour,half3(.66,.49,.25)*light*1.7,dormant*.88);
}
half3 WorldGenWeatheredFoliageColour(half3 colour,float3 position,float3 normal)
{
    colour*=1-_WorldGenSurfaceWeather.x*.22;
    half snow=WorldGenSnowMask(position,normal);
    return lerp(colour,half3(.79,.85,.91),snow);
}
#endif
