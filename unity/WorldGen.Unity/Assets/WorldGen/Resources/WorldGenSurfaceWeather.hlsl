#ifndef WORLDGEN_SURFACE_WEATHER_INCLUDED
#define WORLDGEN_SURFACE_WEATHER_INCLUDED
// One continuous weather state for all resident terrain/vegetation, never tile seeds.
float4 _WorldGenSeason;
float _WorldGenSeasonDryness;
float4 _WorldGenSurfaceWeather;
float4 _WorldGenSnowProfileA,_WorldGenSnowProfileB;
float4 _WorldGenSnowDatum; // reference elevation, sample spacing, enabled, maximum depth
float4 _WorldGenWeatherDatum; // ground altitude datum, curvature, chart origin XZ
float WorldGenWeatherElevation(float3 p)
{
    float2 radial=p.xz+_WorldGenWeatherDatum.zw;
    return p.y+_WorldGenWeatherDatum.x+dot(radial,radial)*_WorldGenWeatherDatum.y;
}
float WorldGenSnowDepth(float3 p)
{
    [branch] if(_WorldGenSnowDatum.z<.5||_WorldGenSnowDatum.w<.001)return 0;
    float t=clamp((WorldGenWeatherElevation(p)-_WorldGenSnowDatum.x)/max(1,_WorldGenSnowDatum.y),0,7);
    int a=min(6,(int)t),b=a+1;
    float da=a<4?_WorldGenSnowProfileA[a]:_WorldGenSnowProfileB[a-4];
    float db=b<4?_WorldGenSnowProfileA[b]:_WorldGenSnowProfileB[b-4];
    return lerp(da,db,t-a)*_WorldGenSnowDatum.z;
}
// Only nearby completed, covered shelters are uploaded. Most fragments reject
// against one combined rectangle; polygon work happens inside an actual roof.
int _WorldGenSnowShelterCount;
float4 _WorldGenSnowShelterWindow;
float4 _WorldGenSnowShelterBounds[16],_WorldGenSnowShelterFrames[16];
float4 _WorldGenSnowShelterRoofA[16],_WorldGenSnowShelterRoofB[16];
float4 _WorldGenSnowShelterMeta[16],_WorldGenSnowShelterHatch[16];
float4 _WorldGenSnowShelterPoints[1024];
float2 WorldGenSnowShelterVertex(int shelter,int index)
{
    float4 packed=_WorldGenSnowShelterPoints[shelter*64+index/2];
    return (index&1)==0?packed.xy:packed.zw;
}
float WorldGenSnowShelterExposure(float3 p)
{
    if(_WorldGenSnowShelterCount==0||any(p.xz<_WorldGenSnowShelterWindow.xy)||any(p.xz>_WorldGenSnowShelterWindow.zw))return 1;
    [loop]for(int shelter=0;shelter<_WorldGenSnowShelterCount;shelter++)
    {
        float4 bounds=_WorldGenSnowShelterBounds[shelter];
        if(any(p.xz<bounds.xy)||any(p.xz>bounds.zw))continue;
        float4 frame=_WorldGenSnowShelterFrames[shelter];float2 delta=p.xz-frame.xy;
        float2 q=float2(frame.z*delta.x-frame.w*delta.y,frame.w*delta.x+frame.z*delta.y);
        float4 meta=_WorldGenSnowShelterMeta[shelter],hatch=_WorldGenSnowShelterHatch[shelter];
        if((meta.z==1&&all(q>=hatch.xy)&&all(q<=hatch.zw))||(meta.z==2&&dot(q-hatch.xy,q-hatch.xy)<=hatch.z*hatch.z))continue;
        bool inside=false;float boundary=1e20;int count=(int)meta.x;
        [loop]for(int i=0,j=count-1;i<count;j=i++)
        {
            float2 a=WorldGenSnowShelterVertex(shelter,j),b=WorldGenSnowShelterVertex(shelter,i);
            if((a.y>q.y)!=(b.y>q.y)&&q.x<(b.x-a.x)*(q.y-a.y)/(b.y-a.y)+a.x)inside=!inside;
            if(meta.y==7)
            {
                float2 edge=b-a;float cross=q.x*edge.y-q.y*edge.x;
                if(abs(cross)>1e-8){float t=(a.x*edge.y-a.y*edge.x)/cross,u=(a.x*q.y-a.y*q.x)/cross;if(t>0&&u>=-1e-6&&u<=1+1e-6)boundary=min(boundary,t);}
            }
        }
        if(!inside)continue;
        float4 roof=_WorldGenSnowShelterRoofA[shelter],extra=_WorldGenSnowShelterRoofB[shelter];float top=roof.x;
        if(meta.y==1)top=roof.y+(roof.x-roof.y)*max(0,1-abs(q.x)/roof.z);
        else if(meta.y==2||meta.y==3||meta.y==4)
        {
            float ez=meta.y==4?max(0,abs(q.y)-extra.y):q.y;
            float radius=q.x*q.x/(roof.z*roof.z)+ez*ez/(roof.w*roof.w);
            if(meta.y==4)radius=q.x*q.x/(roof.z*roof.z)+ez*ez/(roof.z*roof.z);
            top=extra.x+(roof.x-extra.x)*(meta.y==3?max(0,1-sqrt(radius)):sqrt(max(0,1-radius)));
        }
        else if(meta.y==5)top=roof.y+(roof.x-roof.y)*max(0,1-abs(q.y)/roof.w);
        else if(meta.y==6)top=roof.x+extra.z*q.x+extra.w*q.y;
        else if(meta.y==7)top=roof.y+(roof.x-roof.y)*(dot(q,q)<1e-12?1:max(0,1-1/boundary));
        if(p.y<top-meta.w)return 0;
    }
    return 1;
}
float WorldGenSnowMask(float3 p,float3 normalWS)
{
    // Snow sticks on upward-facing shelves, not ceilings or vertical rock.
    float cover=smoothstep(.005,.055,WorldGenSnowDepth(p))*smoothstep(.36,.84,normalWS.y);
    [branch] if(cover<=.001)return 0;
    return cover*WorldGenSnowShelterExposure(p);
}
float WorldGenGroundSnowOffset(float3 p,float3 normalWS)
{
    float depth=WorldGenSnowDepth(p)*smoothstep(.36,.84,normalWS.y);
    [branch] if(depth<=.001)return 0;
    return depth*WorldGenSnowShelterExposure(p);
}
#endif
