Shader "WorldGen/FallingLeaf"
{
    Properties {[HideInInspector] _VegetationSceneEnabled("Shared camera scene",Float)=1 _TreeLeaves("Prepared leaves",2DArray)=""{} _TreeLeafShape("Leaf family",Float)=0}
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout"}
        Pass
        {
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WorldGenVegetationScene.hlsl"
            TEXTURE2D_ARRAY(_TreeLeaves);SAMPLER(sampler_TreeLeaves);float _TreeLeafShape;
            struct A {float4 position:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};
            struct O {float4 position:SV_POSITION;float3 world:TEXCOORD0;float2 uv:TEXCOORD1;half3 color:COLOR;};
            O Vert(A i){O o;o.world=TransformObjectToWorld(i.position.xyz);o.position=TransformWorldToHClip(o.world);o.uv=i.uv;o.color=i.color.rgb;return o;}
            half4 Frag(O i):SV_Target
            {
                half4 leaf=SAMPLE_TEXTURE2D_ARRAY(_TreeLeaves,sampler_TreeLeaves,i.uv,_TreeLeafShape*4);clip(leaf.a-.4);
                clip(40-distance(i.world,_WorldSpaceCameraPos));
                Light sun=GetMainLight();half3 colour=i.color*(.5+leaf.rgb)*(VegetationAmbient(half4(.12,.14,.17,1)).rgb+sun.color*.60);
                return half4(ApplyPlanetAir(colour,i.world,_WorldSpaceCameraPos,VegetationFogLinear(half3(.4,.5,.6)),VegetationFogDistance(60000)),1);
            }
            ENDHLSL
        }
    }
}
