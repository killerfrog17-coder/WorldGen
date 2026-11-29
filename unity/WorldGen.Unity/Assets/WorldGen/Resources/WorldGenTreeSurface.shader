Shader "WorldGen/TreeSurface2"
{
    Properties { [HideInInspector] _VegetationSceneEnabled("Shared camera scene",Float)=0

        _TreeLeaves("Baked shoots",2DArray)=""{} _TreeLeafNormals("Shoot normals",2DArray)=""{}
        _TreeBark("Scanned bark",2DArray)=""{} _TreeBarkNormals("Bark normals",2DArray)=""{}
        _TreeColourViews("Tree albedo views",2DArray)=""{} _TreeNormalViews("Tree normal/depth views",2DArray)=""{}
        [HideInInspector] _TreeLeafHabit("Seasonal leaf habit",Float)=0 [HideInInspector] _TreeSeasonSeed("Inherited autumn pigment",Float)=0
        _TreeLeafShape("Leaf shape",Float)=0 _TreeBarkPattern("Bark",Float)=0
        _Impostor("Multi-view representation",Float)=0 _ImpostorBounds("Centre and radius",Vector)=(0,.5,0,.7)
        [HideInInspector] _ImpostorExtents("Model extents and edge padding",Vector)=(0,0,0,0)
        [HideInInspector] _TreeTightQuad("Trim empty billboard space",Float)=1
        [HideInInspector] _TreeEarlyAlpha("Conservative empty-ray rejection",Float)=1
        [HideInInspector] _TreeViewCutoff("Distant coverage threshold",Float)=.4
        _Wind("Flexibility",Float)=.03 _PlantTraits("Plant traits",Vector)=(.03,.5,.7,1)
        _FogDistance("Fog distance",Float)=60000 _FogColor("Fog",Color)=(.57,.69,.76,1) _AmbientTint("Ambient",Color)=(.12,.14,.17,1)
        [PerRendererData] _Tint("Instance tint",Color)=(1,1,1,1)
        [PerRendererData] _TreeWindSlot("Shared tree wind index",Float)=-1
        [PerRendererData] _LodTransition("Distance transition",Vector)=(0,1,0,0)
    }
    SubShader
    {
        Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"}
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        #include "WorldGenVegetationScene.hlsl"
        #include "WorldGenLodFade.hlsl"
        #include "WorldGenFoliageShadows.hlsl"
        #include "WorldGenWind.hlsl"
        #include "WorldGenTree.hlsl"
        #include "WorldGenSeasonalFoliage.hlsl"
        TEXTURE2D_ARRAY(_TreeLeafNormals);SAMPLER(sampler_TreeLeafNormals);
        TEXTURE2D_ARRAY(_TreeBark);SAMPLER(sampler_TreeBark);
        TEXTURE2D_ARRAY(_TreeBarkNormals);SAMPLER(sampler_TreeBarkNormals);
        #include "WorldGenTreeViews.hlsl"
        float4 _PlantTraits,_ImpostorBounds,_ImpostorExtents,_AmbientTint,_FogColor;
        float _TreeLeafShape,_TreeBarkPattern,_Impostor,_Wind,_FogDistance,_TreeEarlyAlpha,_TreeViewCutoff,_TreeTightQuad;
        float3 _LightDirection;
        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(float4,_Tint)
            UNITY_DEFINE_INSTANCED_PROP(float4,_LodTransition)
            UNITY_DEFINE_INSTANCED_PROP(float,_TreeWindSlot)
        UNITY_INSTANCING_BUFFER_END(Props)
        struct A {float4 positionOS:POSITION;float3 normalOS:NORMAL;float4 tangentOS:TANGENT;float2 uv:TEXCOORD0;float2 mask:TEXCOORD1;float4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
        struct O {float4 positionCS:SV_POSITION;float3 position:TEXCOORD0;float3 normal:TEXCOORD1;float4 tangent:TEXCOORD2;float2 uv:TEXCOORD3;float2 mask:TEXCOORD4;float4 color:COLOR;float3 local:TEXCOORD5;nointerpolation float3 direction:TEXCOORD6;nointerpolation float2 viewLod:TEXCOORD7;
            #if defined(WORLDGEN_TREE_EFFICIENT)
            nointerpolation uint3 viewIndices:TEXCOORD8;nointerpolation float3 viewWeights:TEXCOORD9;float4 viewA:TEXCOORD10;float4 viewB:TEXCOORD11;float4 viewC:TEXCOORD12;
            #endif
            UNITY_VERTEX_INPUT_INSTANCE_ID};
        O vert(A a)
        {
            O o=(O)0;UNITY_SETUP_INSTANCE_ID(a);UNITY_TRANSFER_INSTANCE_ID(a,o);
            float3 p=a.positionOS.xyz;
            if(_Impostor>.5)
            {
                float3 d=normalize(TransformWorldToObject(_WorldSpaceCameraPos)-_ImpostorBounds.xyz),r,u;WorldGenTreeViewBasis(d,r,u);
                float2 halfSize=WorldGenTreeQuadHalfSize(r,u,_ImpostorExtents,_ImpostorBounds.w,_TreeTightQuad);
                p=_ImpostorBounds.xyz+r*(a.uv.x*2-1)*halfSize.x+u*(a.uv.y*2-1)*halfSize.y;
                o.direction=d;o.local=p;
            }
            if(_Impostor<.5)o.local=p;
            float3 world=TransformObjectToWorld(p),root=TransformObjectToWorld(float3(0,0,0));
            if(_Impostor<.5)world=WorldGenTreeWindCached(world,root,a.mask,_Wind,_PlantTraits,UNITY_ACCESS_INSTANCED_PROP(Props,_TreeWindSlot));
            o.position=world;o.positionCS=TransformWorldToHClip(world);o.normal=TransformObjectToWorldNormal(a.normalOS);
            if(_Impostor>.5)
            {
                float3x3 m=(float3x3)GetObjectToWorldMatrix();
                float scale=max(length(float3(m[0][0],m[1][0],m[2][0])),max(length(float3(m[0][1],m[1][1],m[2][1])),length(float3(m[0][2],m[1][2],m[2][2]))));
                o.viewLod=WorldGenTreeViewLod(length(root-_WorldSpaceCameraPos),_ImpostorBounds.w*scale);
                #if defined(WORLDGEN_TREE_EFFICIENT)
                WorldGenPreparedTreeViews prepared=WorldGenPrepareTreeViews(o.local-_ImpostorBounds.xyz,o.direction,_ImpostorBounds.w,o.viewLod);
                o.viewIndices=prepared.indices;o.viewWeights=prepared.weights;o.viewA=prepared.a;o.viewB=prepared.b;o.viewC=prepared.c;
                #endif
            }
            o.tangent=float4(TransformObjectToWorldDir(a.tangentOS.xyz),a.tangentOS.w);o.uv=a.uv;o.mask=a.mask;o.color=a.color;return o;
        }
        void Surface(O i,out half3 albedo,out half3 normal,out half foliage)
        {
            float habit=WorldGenPackedTreeHabit(UNITY_ACCESS_INSTANCED_PROP(Props,_Tint).a);
            if(_Impostor>.5)
            {
                bool early=false;
                #if defined(WORLDGEN_TREE_QUAD_ALPHA) && SHADER_TARGET >= 45
                early=_TreeEarlyAlpha>.5;
                #endif
                half4 color;half3 objectNormal;
                #if defined(WORLDGEN_TREE_EFFICIENT)
                WorldGenPreparedTreeViews prepared;prepared.indices=i.viewIndices;prepared.weights=i.viewWeights;prepared.a=i.viewA;prepared.b=i.viewB;prepared.c=i.viewC;
                WorldGenPreparedTreeSurface(prepared,i.local-_ImpostorBounds.xyz,i.direction,_ImpostorBounds.w,i.viewLod,early,color,objectNormal);
                #else
                WorldGenTreeSurface(i.local-_ImpostorBounds.xyz,i.direction,_ImpostorBounds.w,i.viewLod,early,color,objectNormal);
                #endif
                clip(color.a-_TreeViewCutoff);albedo=color.rgb;normal=TransformObjectToWorldNormal(objectNormal);foliage=WorldGenBakedLeafMask(albedo);
                WorldGenSeasonalLeafClip(i.local-_ImpostorBounds.xyz,foliage,habit);
            }
            else
            {
                foliage=step(.5,i.mask.y);albedo=SRGBToLinear(i.color.rgb);normal=normalize(i.normal);
                WorldGenSeasonalLeafClip(i.local,foliage,habit);
                if(i.mask.y>.5&&i.mask.y<2.5)
                {
                    float layer=i.mask.y>1.5?_TreeLeafShape*4+round((i.mask.y-2)*10):20;
                    half4 tex=SAMPLE_TEXTURE2D_ARRAY(_TreeLeaves,sampler_TreeLeaves,i.uv,layer);if(i.mask.y>1.5)clip(tex.a-.4);albedo*=tex.rgb;
                    half3 detail=SAMPLE_TEXTURE2D_ARRAY(_TreeLeafNormals,sampler_TreeLeafNormals,i.uv,layer).rgb*2-1;
                    half3 t=normalize(i.tangent.xyz);normal=normalize(normal+(t*detail.x+cross(normal,t)*i.tangent.w*detail.y)*.45);
                }
                albedo*=.72+.28*saturate(i.mask.x*1.7);
                if(foliage<.5)
                {
                    albedo*=SAMPLE_TEXTURE2D_ARRAY(_TreeBark,sampler_TreeBark,i.uv,_TreeBarkPattern).rgb;
                    half3 detail=SAMPLE_TEXTURE2D_ARRAY(_TreeBarkNormals,sampler_TreeBarkNormals,i.uv,_TreeBarkPattern).rgb*2-1;
                    half3 t=normalize(i.tangent.xyz);normal=normalize(normal+(t*detail.x+cross(normal,t)*i.tangent.w*detail.y)*.40);
                }
            }
            albedo=WorldGenSeasonalTreeColour(albedo,foliage,habit);
            albedo*=SRGBToLinear(UNITY_ACCESS_INSTANCED_PROP(Props,_Tint).rgb);
            albedo=WorldGenWeatheredFoliageColour(albedo,i.position,normal);
        }
        half4 frag(O i,FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(i);WorldGenScatterFade(i.positionCS.xy,UNITY_ACCESS_INSTANCED_PROP(Props,_LodTransition));
            half3 albedo,n;half foliage;Surface(i,albedo,n,foliage);
            // Crown-envelope normals describe a volume, not the arbitrary side
            // of a shoot card. Only actual blade/wood surfaces flip by face.
            if(_Impostor<.5&&i.mask.y<1.5)n*=IS_FRONT_VFACE(face,1,-1);
            half canopy;Light sun=WorldGenFoliageLight(i.position,canopy);
            half diffuse=saturate((dot(n,sun.direction)+foliage*.2)/(1+foliage*.2));
            half transmission=foliage*.14*pow(saturate(dot(-n,sun.direction)),2);
            half3 color=albedo*(VegetationAmbient(_AmbientTint).rgb*(1.4*WorldGenCanopyAmbient(canopy))+sun.color*(diffuse+transmission)*sun.shadowAttenuation)+SecondaryCelestialLight(n,albedo);
            color+=CampDiffuseLight(i.position,n,albedo);
            return half4(ApplyPlanetAir(color,i.position,_WorldSpaceCameraPos,VegetationFogLinear(SRGBToLinear(_FogColor.rgb)),VegetationFogDistance(_FogDistance)),1);
        }
        half4 depthFrag(O i):SV_Target
        {UNITY_SETUP_INSTANCE_ID(i);WorldGenScatterFade(i.positionCS.xy,UNITY_ACCESS_INSTANCED_PROP(Props,_LodTransition));half3 c,n;half f;Surface(i,c,n,f);return 0;}
        O shadowVert(A a)
        {
            O o=vert(a);o.positionCS=TransformWorldToHClip(ApplyShadowBias(o.position,normalize(o.normal),_LightDirection));
            #if UNITY_REVERSED_Z
            o.positionCS.z=min(o.positionCS.z,UNITY_NEAR_CLIP_VALUE*o.positionCS.w);
            #else
            o.positionCS.z=max(o.positionCS.z,UNITY_NEAR_CLIP_VALUE*o.positionCS.w);
            #endif
            return o;
        }
        ENDHLSL
        Pass
        {
            Tags {"LightMode"="UniversalForward"} Cull Off
            HLSLPROGRAM
            #pragma target 4.0
            #pragma target 4.5 WORLDGEN_TREE_QUAD_ALPHA
            #pragma multi_compile_local _ WORLDGEN_TREE_QUAD_ALPHA
            #pragma multi_compile _ WORLDGEN_FLAT_TREE_DEPTH
            #pragma multi_compile_local _ WORLDGEN_TREE_EFFICIENT
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags {"LightMode"="ShadowCaster"} Cull Off ColorMask 0 ZWrite On
            HLSLPROGRAM
            #pragma target 4.0
            #pragma target 4.5 WORLDGEN_TREE_QUAD_ALPHA
            #pragma multi_compile_local _ WORLDGEN_TREE_QUAD_ALPHA
            #pragma multi_compile _ WORLDGEN_FLAT_TREE_DEPTH
            #pragma multi_compile_local _ WORLDGEN_TREE_EFFICIENT
            #pragma vertex shadowVert
            #pragma fragment depthFrag
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "FoliageDepth" Tags {"LightMode"="WorldGenFoliageDepth"} Cull Off ColorMask 0 ZWrite On
            HLSLPROGRAM
            #pragma target 4.0
            #pragma target 4.5 WORLDGEN_TREE_QUAD_ALPHA
            #pragma multi_compile_local _ WORLDGEN_TREE_QUAD_ALPHA
            #pragma multi_compile _ WORLDGEN_FLAT_TREE_DEPTH
            #pragma multi_compile_local _ WORLDGEN_TREE_EFFICIENT
            #pragma vertex vert
            #pragma fragment depthFrag
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags {"LightMode"="DepthOnly"} Cull Off ColorMask R ZWrite On
            HLSLPROGRAM
            #pragma target 4.0
            #pragma target 4.5 WORLDGEN_TREE_QUAD_ALPHA
            #pragma multi_compile_local _ WORLDGEN_TREE_QUAD_ALPHA
            #pragma multi_compile _ WORLDGEN_FLAT_TREE_DEPTH
            #pragma multi_compile_local _ WORLDGEN_TREE_EFFICIENT
            #pragma vertex vert
            #pragma fragment depthFrag
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
