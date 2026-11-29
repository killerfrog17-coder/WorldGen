Shader "WorldGen/PortableItem"
{
    Properties
    {
        _SkyExposure("Interior daylight exposure",Range(0,1))=1
        _HuntingClue("Physical hunting evidence",Float)=0
        _SourceCoats("Original animal coats",2DArray)=""{}
        _ItemSurfaces("Shared craft surface atlas",2D)="white"{}
        _CampThatch("Reed thatch albedo",2D)="white"{}
        _ClothingAlbedo("Shared cloth leather and mail atlas",2D)="white"{}
        _ClothingNormal("Shared clothing normal atlas",2D)="bump"{}
        _BuildingAlbedo("Shared plaster stone and timber atlas",2D)="white"{}
        _UrbanSoil("Existing terrain soil array",2DArray)=""{}
        _HasFur("Use original coat",Float)=0 _Coat("Coat",Float)=0
        _FurRect("Torso UV rectangle",Vector)=(0,0,1,1)
        _MarkColour("Ochre marking",Color)=(.65,.24,.1,1) _MarkCoverage("Applied pigment",Float)=0
        _Preview("Inventory lighting",Float)=0 _Wearer("Camera-scoped wearer",Float)=0
        _BaseMap("Shadow opacity",2D)="white"{} _BaseColor("Shadow tint",Color)=(1,1,1,1) _Cutoff("Cutoff",Float)=0 _Cull("Cull",Float)=0
        _VegetationSceneEnabled("Shared lighting",Float)=1 _FogDistance("Fog distance",Float)=60000
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        #include "WorldGenLighting.hlsl"
        #include "WorldGenVegetationScene.hlsl"
        #include "WorldGenAir.hlsl"
        TEXTURE2D_ARRAY(_SourceCoats);SAMPLER(sampler_SourceCoats);
        TEXTURE2D(_ItemSurfaces);SAMPLER(sampler_ItemSurfaces);
        TEXTURE2D(_CampThatch);SAMPLER(sampler_CampThatch);
        TEXTURE2D(_ClothingAlbedo);SAMPLER(sampler_ClothingAlbedo);
        TEXTURE2D(_ClothingNormal);SAMPLER(sampler_ClothingNormal);
        TEXTURE2D(_BuildingAlbedo);SAMPLER(sampler_BuildingAlbedo);
        TEXTURE2D_ARRAY(_UrbanSoil);SAMPLER(sampler_UrbanSoil);
        float _SkyExposure,_HuntingClue,_WorldGenHuntingVision;float _HasFur,_Coat,_Preview,_Wearer,_FogDistance,_MarkCoverage;float4 _FurRect,_MarkColour;float _WorldGenFirstPersonHumanId;
        struct A{float4 position:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;float2 surface:TEXCOORD1;half4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
        struct O{float4 position:SV_POSITION;float3 world:TEXCOORD0;float3 normal:TEXCOORD1;float2 uv:TEXCOORD2;half4 color:COLOR;nointerpolation float surface:TEXCOORD3;};
        O vert(A a){UNITY_SETUP_INSTANCE_ID(a);O o;o.position=TransformObjectToHClip(a.position.xyz);o.world=TransformObjectToWorld(a.position.xyz);o.normal=TransformObjectToWorldNormal(a.normal);o.uv=a.uv;o.color=a.color;o.surface=a.surface.x;return o;}
        void ClipWearer(){clip(_Preview<.5&&_Wearer>.5&&_WorldGenFirstPersonHumanId>.5&&abs(_Wearer-_WorldGenFirstPersonHumanId)<.25?-1:1);}
        void ClipUrbanEdge(O i)
        {
            [branch] if(i.surface>23.5&&i.surface<24.5)
            {
                float edge=saturate(min(i.uv.x,i.color.a-i.uv.x)/.15);
                float2 pixel=floor(i.uv*64);
                float threshold=frac(sin(dot(pixel,float2(12.9898,78.233)))*43758.5453);
                clip(edge-threshold-.001);
            }
        }
        ENDHLSL
        Pass
        {
            Tags {"LightMode"="UniversalForward"} Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            half4 frag(O i,FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                ClipWearer();ClipUrbanEdge(i);half3 color=i.color.rgb;bool copper=i.surface>9.5&&i.surface<10.5;
                float slot=clamp(round(i.surface),0,7);float2 tile=float2(fmod(slot,4),1-floor(slot/4));
                float2 grain=1-abs(frac(i.uv*2)*2-1);float2 texuv=(tile+lerp(.012,.988,grain))*float2(.25,.5);
                half3 surface=i.surface>7.5?half3(1,1,1):SAMPLE_TEXTURE2D(_ItemSurfaces,sampler_ItemSurfaces,texuv).rgb;
                color=i.surface>7.5?i.color.rgb:surface*(.7+.6*i.color.rgb);
                [branch] if(i.surface>8.5&&i.surface<9.5)color=SAMPLE_TEXTURE2D(_CampThatch,sampler_CampThatch,i.uv*.7).rgb*(.8+.3*i.color.rgb);
                [branch] if(i.surface>23.5&&i.surface<24.5)
                {
                    // Reuse the generated terrain soil, at its existing two
                    // metre scale. A narrow stable stipple softens lane edges
                    // without transparent overdraw or a second ground asset.
                    color=SAMPLE_TEXTURE2D_ARRAY(_UrbanSoil,sampler_UrbanSoil,i.uv*.5,0).rgb*i.color.rgb;
                }
                if(_HasFur>.5&&i.color.a>.5)color=SAMPLE_TEXTURE2D_ARRAY(_SourceCoats,sampler_SourceCoats,lerp(_FurRect.xy,_FurRect.zw,saturate(i.uv)),_Coat).rgb;
                if(_MarkCoverage>.5)color=lerp(color,_MarkColour.rgb,.8*step(.34,frac(i.uv.y*3)));
                half3 n=normalize(i.normal)*IS_FRONT_VFACE(face,1,-1);
                [branch] if(i.surface>17.5&&i.surface<23.5)
                {
                    float index=round(i.surface)-18;float2 cell=float2(fmod(index,3),1-floor(index/3));
                    float2 atlasuv=(cell+lerp(.018,.982,frac(i.uv)))/float2(3,2);
                    color=SAMPLE_TEXTURE2D_GRAD(_BuildingAlbedo,sampler_BuildingAlbedo,atlasuv,ddx(i.uv)/float2(3,2),ddy(i.uv)/float2(3,2)).rgb*(.65+.45*i.color.rgb);
                }
                bool clothing=i.surface>10.5&&i.surface<16.5;
                bool iron=i.surface>15.5&&i.surface<17.5;
                [branch] if(clothing)
                {
                    float index=round(i.surface)-11;
                    float2 cell=float2(fmod(index,3),1-floor(index/3));
                    float2 localuv=frac(i.uv*4);
                    float2 atlasuv=(cell+lerp(.018,.982,localuv))/float2(3,2);
                    float2 gx=ddx(i.uv)*4/float2(3,2),gy=ddy(i.uv)*4/float2(3,2);
                    color=SAMPLE_TEXTURE2D_GRAD(_ClothingAlbedo,sampler_ClothingAlbedo,atlasuv,gx,gy).rgb*(.55+.65*i.color.rgb);
                    half3 detail=UnpackNormal(SAMPLE_TEXTURE2D_GRAD(_ClothingNormal,sampler_ClothingNormal,atlasuv,gx,gy));
                    detail.xy*=iron?.55:.22;
                    detail=normalize(detail);
                    // Cotangent frame from the sewn surface UVs: shared skinned
                    // garments need no per-actor tangent or material allocation.
                    float3 dp1=ddx(i.world),dp2=ddy(i.world);float2 du1=ddx(i.uv),du2=ddy(i.uv);
                    float3 p2=cross(dp2,n),p1=cross(n,dp1);
                    float3 tangent=p2*du1.x+p1*du2.x,bitangent=p2*du1.y+p1*du2.y;
                    float inv=rsqrt(max(1e-12,max(dot(tangent,tangent),dot(bitangent,bitangent))));
                    n=normalize(tangent*(detail.x*inv)+bitangent*(detail.y*inv)+n*detail.z);
                }
                if(_Preview>.5){half light=.45+.5*saturate(dot(n,normalize(float3(-.5,.8,-.6))));if(copper)light+=.28*pow(saturate(dot(n,normalize(float3(-.3,.5,-1)))),12);return half4(color*light,1);}
                InputData input=(InputData)0;input.positionWS=i.world;input.normalWS=n;input.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.world);
                input.shadowCoord=TransformWorldToShadowCoord(i.world);input.bakedGI=VegetationAmbient(float4(.12,.14,.17,1)).rgb;input.shadowMask=1;
                input.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.position);
                SurfaceData material=(SurfaceData)0;material.albedo=color;material.alpha=1;material.occlusion=1;material.normalTS=half3(0,0,1);
                // Existing natural surfaces stay rough; tagged copper uses the shared PBR path.
                // One shared albedo read;
                // no generated per-item normal/mask textures or reflection maps.
                material.smoothness=slot<.5?.28:slot<1.5?.16:slot<2.5?.05:slot<3.5?.1:slot<4.5?.14:slot<5.5?.24:.04;
                if(copper){material.metallic=.8;material.smoothness=.38;}
                if(clothing)material.smoothness=i.surface>13.5&&i.surface<14.5?.23:.07;
                if(iron){material.metallic=.85;material.smoothness=.32;}
                if(_HasFur>.5&&i.color.a>.5)material.smoothness=.04;
                color=WorldGenCanopyPbr(UniversalFragmentPBR(input,material).rgb,material.albedo,input.bakedGI,1,WorldGenCanopyShadow(1,i.world))+SecondaryCelestialLight(n,material.albedo);
                color=color*_SkyExposure+CampDiffuseLight(i.world,n,material.albedo);
                color=lerp(color,ApplyPlanetAir(color,i.world,_WorldSpaceCameraPos,VegetationFogLinear(SRGBToLinear(float3(.57,.69,.76))),VegetationFogDistance(_FogDistance)),_SkyExposure);
                color=lerp(color,color*.6+half3(.65,.39,.07),_HuntingClue*_WorldGenHuntingVision);return half4(color,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        Pass
        {
            Name "DepthOnly" Tags {"LightMode"="DepthOnly"} ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragDepth
            #pragma multi_compile_instancing
            half4 fragDepth(O i):SV_Target{ClipWearer();ClipUrbanEdge(i);return 0;}
            ENDHLSL
        }
    }
}
