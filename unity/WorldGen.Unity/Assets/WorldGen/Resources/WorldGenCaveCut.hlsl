#ifndef WORLDGEN_CAVE_CUT_INCLUDED
#define WORLDGEN_CAVE_CUT_INCLUDED
int _WorldGenCaveCutCount;
float4 _WorldGenCaveCutStart[8],_WorldGenCaveCutEnd[8],_WorldGenCaveCutRight[8];
float4x4 _WorldGenCaveWorldToLocal;
float4 _WorldGenCaveCutWorldMin,_WorldGenCaveCutWorldMax;
void WorldGenCutCaveMouth(float3 positionWS)
{
    [branch] if(_WorldGenCaveCutCount<=0)return;
    [branch] if(any(positionWS<_WorldGenCaveCutWorldMin.xyz)||any(positionWS>_WorldGenCaveCutWorldMax.xyz))return;
    float3 p=mul(_WorldGenCaveWorldToLocal,float4(positionWS,1)).xyz;
    [loop] for(int n=0;n<_WorldGenCaveCutCount;n++)
    {
        float4 a=_WorldGenCaveCutStart[n],b=_WorldGenCaveCutEnd[n];float2 direction=b.xz-a.xz;
        float t=dot(p.xz-a.xz,direction)/max(.001,dot(direction,direction));
        if(t<0||t>1)continue;
        float wave=sin(t*3.14159265);wave*=wave;
        float lateral=dot(p.xz-lerp(a.xz,b.xz,t),_WorldGenCaveCutRight[n].xy);
        float width=a.w*(1+.18*wave),height=b.w*(1+.12*wave),x=abs(lateral)/(width*.5);
        if(x>=1)continue;
        float skirt=max(0,(x-.72)/.28),skew=_WorldGenCaveCutRight[n].z*wave*lateral/(width*.5),base=lerp(a.y,b.y,t);
        float floor=base+height*.4*skirt*skirt+skew*.2;
        float roof=base+height*(.55+.45*sqrt(max(0,1-x*x)))+skew*(1-x*x);
        float signedX=lateral/(width*.5),phase=_WorldGenCaveCutRight[n].w;
        roof+=height*(.065*(sin(signedX*7+phase)+.45*sin(signedX*15-phase))*(.2+.8*(1-x*x))+.08*sin(phase+t*13+signedX*5)*wave*(1-x*x));
        // Keep a small overlap behind the rock lip. The analytic profile and
        // finite mesh triangles otherwise leave hairline sky leaks at scallops.
        if(p.y>=floor+.02&&p.y<=roof-.12)clip(-1);
    }
}
#endif
