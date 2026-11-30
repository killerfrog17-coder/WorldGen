Shader "WorldGen/GeographicRiver"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+6" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _MapMode,_MapUnitsPerPixel,_TileSlot,_Linear;
            #include "WorldGenMapGeography.hlsl"
            struct A {float4 positionOS:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;};
            struct V {float4 positionCS:SV_POSITION;float2 location:TEXCOORD0;float edge:TEXCOORD1;};
            V vert(A i)
            {
                V o;float3 p=i.positionOS.xyz;
                p.xy+=i.normal.xy*max(i.normal.z,_MapUnitsPerPixel*.65);
                o.location=TransformObjectToWorld(p).xy;o.positionCS=TransformObjectToHClip(p);o.edge=i.uv.x;return o;
            }
            half4 frag(V i):SV_Target
            {
                clip(2-abs(i.location.x));int tile=mapTileAt(i.location);if(tile<0)discard;
                if(abs(_MapInfo[tile].x-_TileSlot)>.1)discard;
                float2 address=float2(frac((i.location.x*90+_MapLongitude+180)/360),(1-i.location.y)*.5);
                float2 uv=((address-_MapRects[tile].xy)/_MapRects[tile].zw*64+1.5)/67;
                float4 geography=SAMPLE_TEXTURE2D_ARRAY_LOD(_MapFields,sampler_MapFields,uv,_TileSlot,0);
                geography.g=mapWater(address,tile);
                if(geography.b>.5&&geography.g>0)discard;
                float alpha=1-smoothstep(1-max(.08,fwidth(i.edge)),1,abs(i.edge));clip(alpha-.005);
                float3 color=float3(.055,.27,.39);if(_Linear>.5)color=pow(color,2.2);return half4(color,alpha);
            }
            ENDHLSL
        }
    }
}
