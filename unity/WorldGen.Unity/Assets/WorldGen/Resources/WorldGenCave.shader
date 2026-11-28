Shader "WorldGen/Cave"
{
    Properties
    {
        _CliffAlbedo("Existing generated rock albedo",2DArray)=""{}
        _CliffNormals("Existing generated rock normals",2DArray)=""{}
        _RockLayer("Massive or stratified rock layer",Float)=1
        _TextureMetres("Physical texture repeat",Float)=8
        _NormalStrength("Rock normal relief",Range(0,1.5))=.85
        _BaseTint("Mineral tint",Color)=(.88,.91,.88,1)
        _Dampness("Damp stone",Range(0,1))=.7
        _DaylightReach("Entrance sky penetration metres",Float)=14
        _VegetationSceneEnabled("Use existing shared scene lighting",Float)=1
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        #include "WorldGenLighting.hlsl"
        #include "WorldGenVegetationScene.hlsl"
        TEXTURE2D_ARRAY(_CliffAlbedo);SAMPLER(sampler_CliffAlbedo);
        TEXTURE2D_ARRAY(_CliffNormals);SAMPLER(sampler_CliffNormals);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseTint;
        float _RockLayer,_TextureMetres,_NormalStrength,_Dampness,_DaylightReach;
        CBUFFER_END
        struct A{float4 position:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;float4 color:COLOR;};
        struct O{float4 position:SV_POSITION;float3 world:TEXCOORD0;float3 local:TEXCOORD1;float3 normal:TEXCOORD2;float distance:TEXCOORD3;float4 color:COLOR;};
        O vert(A a)
        {O o;o.world=TransformObjectToWorld(a.position.xyz);o.position=TransformWorldToHClip(o.world);o.local=a.position.xyz;o.normal=a.normal;o.distance=a.uv.x;o.color=a.color;return o;}
        ENDHLSL
        Pass
        {
            Name "Forward" Tags{"LightMode"="UniversalForward"} Cull Back ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            half4 frag(O i):SV_Target
            {
                float3 normalOS=normalize(i.normal),weights=pow(abs(normalOS),4);weights/=max(.0001,dot(weights,1));
                float3 p=i.local/max(.1,_TextureMetres);int layer=(int)round(_RockLayer);
                half3 albedo=SAMPLE_TEXTURE2D_ARRAY(_CliffAlbedo,sampler_CliffAlbedo,p.yz,layer).rgb*weights.x+
                    SAMPLE_TEXTURE2D_ARRAY(_CliffAlbedo,sampler_CliffAlbedo,p.xz,layer).rgb*weights.y+
                    SAMPLE_TEXTURE2D_ARRAY(_CliffAlbedo,sampler_CliffAlbedo,p.xy,layer).rgb*weights.z;
                float2 nx=SAMPLE_TEXTURE2D_ARRAY(_CliffNormals,sampler_CliffNormals,p.yz,layer).xy*2-1;
                float2 ny=SAMPLE_TEXTURE2D_ARRAY(_CliffNormals,sampler_CliffNormals,p.xz,layer).xy*2-1;
                float2 nz=SAMPLE_TEXTURE2D_ARRAY(_CliffNormals,sampler_CliffNormals,p.xy,layer).xy*2-1;
                float3 bump=float3(0,nx.x,nx.y)*weights.x+float3(ny.x,0,ny.y)*weights.y+float3(nz.x,nz.y,0)*weights.z;
                normalOS=normalize(normalOS+(bump-normalOS*dot(normalOS,bump))*_NormalStrength);
                half3 n=normalize(TransformObjectToWorldNormal(normalOS)),viewDirection=GetWorldSpaceNormalizeViewDir(i.world);
                float broad=.5+.5*sin(i.local.x*.43+i.local.z*.17+sin(i.local.y*.31));
                float damp=saturate(_Dampness*i.color.g*(.7+.6*broad));
                albedo*=_BaseTint.rgb*i.color.r*lerp(1,.64,damp);
                // Sky light reaches the mouth, then vanishes. Fire/torch light
                // uses its actual source and range, independent of this factor.
                half sky=saturate(1-i.distance/max(1,_DaylightReach));sky*=sky;
                SurfaceData surface=(SurfaceData)0;surface.albedo=albedo;surface.alpha=1;surface.occlusion=1;surface.smoothness=lerp(.13,.49,damp);surface.normalTS=half3(0,0,1);
                BRDFData brdf;InitializeBRDFData(surface,brdf);
                InputData inputData=(InputData)0;inputData.positionWS=i.world;inputData.normalWS=n;inputData.viewDirectionWS=viewDirection;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.position);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));sun.color*=sky;
                half3 color=LightingPhysicallyBased(brdf,sun,n,viewDirection);
                color+=albedo*VegetationAmbient(float4(.12,.14,.17,1)).rgb*sky*i.color.b;
                color+=SecondaryCelestialLight(n,albedo)*sky;
                #if defined(_ADDITIONAL_LIGHTS)
                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for(uint lightIndex=0;lightIndex<min(URP_FP_DIRECTIONAL_LIGHTS_COUNT,MAX_VISIBLE_LIGHTS);lightIndex++)
                {Light light=GetAdditionalLight(lightIndex,i.world,half4(1,1,1,1));light.color*=sky;color+=LightingPhysicallyBased(brdf,light,n,viewDirection);}
                #endif
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light light=GetAdditionalLight(lightIndex,i.world,half4(1,1,1,1));color+=LightingPhysicallyBased(brdf,light,n,viewDirection);
                LIGHT_LOOP_END
                #endif
                color+=CampDiffuseLight(i.world,n,albedo);
                [loop] for(int fire=0;fire<_WorldGenCampLightCount;fire++)
                {
                    float3 delta=_WorldGenCampLightPositions[fire].xyz-i.world;float d2=dot(delta,delta);
                    float edge=saturate(1-d2/max(.01,_WorldGenCampLightPositions[fire].w));
                    float spec=pow(saturate(dot(n,normalize(delta*rsqrt(max(.001,d2))+viewDirection))),48)*damp*.12;
                    color+=_WorldGenCampLightColours[fire].rgb*(spec*edge*edge/(1+d2));
                }
                // No surface weather/sky fog is applied to underground rock.
                return half4(color,1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags{"LightMode"="ShadowCaster"} Cull Off ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex shadowVert
            #pragma fragment shadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection,_LightPosition;
            float4 shadowVert(A a):SV_POSITION
            {
                float3 world=TransformObjectToWorld(a.position.xyz),normal=TransformObjectToWorldNormal(a.normal);
                float3 direction=_LightDirection;
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                direction=normalize(_LightPosition-world);
                #endif
                float4 p=TransformWorldToHClip(ApplyShadowBias(world,normal,direction));
                #if UNITY_REVERSED_Z
                p.z=min(p.z,UNITY_NEAR_CLIP_VALUE);
                #else
                p.z=max(p.z,UNITY_NEAR_CLIP_VALUE);
                #endif
                return p;
            }
            half4 shadowFrag():SV_Target{return 0;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags{"LightMode"="DepthOnly"} Cull Back ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment depthFrag
            half4 depthFrag(O i):SV_Target{return 0;}
            ENDHLSL
        }
    }
}
