Shader "WorldGen/VertexSurface"
{
    Properties { _Unlit ("Unlit data colors", Float) = 0 _MapMode ("Map clipping", Float) = 0 _UsePalette ("Cell palette", Float) = 0 _SmallFeatures ("Subpixel feature visibility", Float) = 0 _Natural ("Continuous terrain", Float) = 0 _Linear ("Linear colors", Float) = 0 _Palette ("Palette", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Unlit, _MapMode, _UsePalette, _Natural, _Linear, _SmallFeatures, _Simulation, _SatelliteOpacity, _OverlayOpacity, _BlendCells, _PaletteHeight; TEXTURE2D(_Palette); SAMPLER(sampler_Palette); TEXTURE2D(_HumanMask); SAMPLER(sampler_HumanMask);
            struct Attributes {float4 positionOS:POSITION;float4 color:COLOR;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;float3 mapPosition:TEXCOORD1;float2 naturalHeight:TEXCOORD2;float2 blendCells:TEXCOORD3;};
            struct Varyings {float4 positionCS:SV_POSITION;float4 color:COLOR;float3 normalWS:TEXCOORD0;float mapX:TEXCOORD1;float2 uv:TEXCOORD2;float3 localSphere:TEXCOORD3;float height:TEXCOORD4;float4 human:TEXCOORD5;float3 civicTint:TEXCOORD6;float mapY:TEXCOORD7;};
            #include "WorldGenMapGeography.hlsl"
            float hash3(float3 p){return frac(sin(dot(p,float3(127.1,311.7,74.7)))*43758.5453);}
            float noise3(float3 p){float3 b=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(lerp(hash3(b),hash3(b+float3(1,0,0)),f.x),lerp(hash3(b+float3(0,1,0)),hash3(b+float3(1,1,0)),f.x),f.y),lerp(lerp(hash3(b+float3(0,0,1)),hash3(b+float3(1,0,1)),f.x),lerp(hash3(b+float3(0,1,1)),hash3(b+float3(1,1,1)),f.x),f.y),f.z);}
            float2 cellUV(float id){return float2((fmod(id,2048)+.5)/2048,(floor(id/2048)+.5)/_PaletteHeight);}
            float _Regional,_RegionalHeight,_RegionalBackground,_DatedCells;
            TEXTURE2D(_RegionalCells);SAMPLER(sampler_RegionalCells);TEXTURE2D(_RegionalColors);SAMPLER(sampler_RegionalColors);TEXTURE2D(_RegionalBack);SAMPLER(sampler_RegionalBack);
            float regionIndex(float2 uv){float3 bytes=floor(SAMPLE_TEXTURE2D_LOD(_RegionalCells,sampler_RegionalCells,uv,0).rgb*255+.5);return dot(bytes,float3(1,256,65536))-1;}
            float2 regionUV(float index){return float2((fmod(index,2048)+.5)/2048,(floor(index/2048)+.5)/_RegionalHeight);}
            float4 humanMask(float2 uv)
            {
                if(_Regional<.5)return SAMPLE_TEXTURE2D_LOD(_HumanMask,sampler_HumanMask,uv,0);
                float4 cell=SAMPLE_TEXTURE2D_LOD(_RegionalCells,sampler_RegionalCells,uv,0);float index=regionIndex(uv);
                if(index<0)return float4(0,0,0,cell.a);
                float4 color=SAMPLE_TEXTURE2D_LOD(_RegionalColors,sampler_RegionalColors,regionUV(index),0);
                if(color.a<.9)color.a=cell.a;else if(cell.a<.1)color.a=color.a>.94?60.0/255:50.0/255;
                return color;
            }
            // Continuous natural-map colour uses the existing per-cell dated
            // palette. Corners share the same three contributors at every zoom;
            // no separate material tiles or duplicate land-palette preparation.
            float3 naturalColor(float2 uv)
            {
                if(_Regional>.5&&_RegionalBackground>.5)
                {
                    if(_DatedCells>.5)return SAMPLE_TEXTURE2D_LOD(_RegionalBack,sampler_RegionalBack,uv,0).rgb;
                    float index=regionIndex(uv);if(index>=0)return SAMPLE_TEXTURE2D_LOD(_RegionalBack,sampler_RegionalBack,regionUV(index),0).rgb;
                }
                return SAMPLE_TEXTURE2D_LOD(_Palette,sampler_Palette,uv,0).rgb;
            }
            Varyings vert(Attributes i)
            {
                Varyings o;float3 p=_MapMode>.5?i.mapPosition:i.positionOS.xyz;
                o.uv=i.uv;o.mapX=TransformObjectToWorld(p).x;o.mapY=TransformObjectToWorld(p).y;o.positionCS=TransformObjectToHClip(p);
                o.color=_Natural>.5?float4(naturalColor(i.uv),1):i.color;
                if(_BlendCells>.5)o.color.rgb=(o.color.rgb+naturalColor(cellUV(i.blendCells.x))+naturalColor(cellUV(i.blendCells.y)))/3;
                o.normalWS=TransformObjectToWorldNormal(length(i.normalOS)>.1?i.normalOS:normalize(i.positionOS.xyz));o.localSphere=normalize(i.positionOS.xyz);o.height=i.naturalHeight.x;
                float code=humanMask(i.uv).a;o.human=float4(code<.3?1:0,(code>.5||code>.1&&code<.3)?1:0,(code>.95||code>.2&&code<.3)?1:0,code>.88?.24:code>.8?.46:code>.73?.70:.78);
                o.civicTint=(code>.9&&code<.97||code>.18&&code<.245)?humanMask(i.uv).rgb:o.human.www;return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                if(_SmallFeatures>.5)clip(abs(i.height)/max(1e-9,length(fwidth(normalize(i.localSphere))))-.65);
                if(_MapMode>.5)clip(2-abs(i.mapX));float light=lerp(.55+.45*saturate(dot(normalize(i.normalWS),normalize(float3(-.5,.7,-1)))),1,_Unlit);
                float3 color=_UsePalette>.5 && _Natural<.5?SAMPLE_TEXTURE2D(_Palette,sampler_Palette,i.uv).rgb:i.color.rgb;
                if(_Natural>.5)
                {
                    if(_MapMode<.5)
                    {
                        float3 p=normalize(i.localSphere);float fine=1-smoothstep(.0002,.0015,length(fwidth(p)));
                        color*=1+.045*(noise3(p*45)-.5)+.08*(noise3(p*600)-.5)*fine;
                    }
                    float3 ocean=lerp(float3(.025,.08,.16),float3(.12,.48,.56),saturate((i.height+6500)/6500));if(_Linear>.5)ocean=pow(ocean,2.2);
                    float aa=max(1,fwidth(i.height));color=lerp(ocean,color,smoothstep(-aa,aa,i.height));
                }
                if(_Natural<.5&&_Regional>.5&&_RegionalBackground>.5){float index=regionIndex(i.uv);if(_DatedCells>.5)color=SAMPLE_TEXTURE2D(_RegionalBack,sampler_RegionalBack,i.uv).rgb;else if(index>=0)color=SAMPLE_TEXTURE2D(_RegionalBack,sampler_RegionalBack,regionUV(index)).rgb;}
                float3 residentColor=color;
                float4 geo;float3 satellite;float reliefLight,coast,waterSpacing;
                bool detailed=mapDetail(float2(i.mapX,i.mapY),geo,satellite,reliefLight,coast,waterSpacing);
                // Macro tiles must never replace a sharper resident cell coast.
                detailed=detailed&&geo.a>.5;
                float depth=geo.g*16384;bool geographicWater=detailed&&geo.a>.5&&_MapDetailWater>.5&&waterSpacing<=_MapCoastSpacing;
                if(detailed)
                {
                    float h=geo.r*16384;
                    float3 elevation=SAMPLE_TEXTURE2D(_MapElevationLut,sampler_MapElevationLut,float2(saturate((max(0,_Natural>.5?i.height:h)+11000)/22000),.5)).rgb;
                    if(_MapDetailStyle>0.5&&_MapDetailStyle<1.5){if(_Natural>.5)satellite=i.color.rgb;else if(_Linear>.5)satellite=pow(satellite,2.2);color=satellite*reliefLight;}
                    else if(_MapDetailStyle>1.5&&_MapDetailStyle<2.5)color=elevation*reliefLight;
                    else if(_MapDetailStyle>2.5&&_MapDetailStyle<3.5){float grey=saturate((h+5000)/11000);color=grey.xxx;}
                    else if(_MapDetailStyle>3.5&&_MapDetailStyle<4.5)color=(elevation*.45+float3(.5,.52,.46)*.55)*reliefLight;
                    else if(_MapDetailStyle>4.5&&_MapDetailStyle<5.5)color=h<0?elevation:float3(.32,.4,.35);
                    if(geographicWater){float3 water=lerp(float3(.035,.20,.29),float3(.025,.08,.16),saturate(-h/5000));if(geo.b<.5)water=float3(.055,.27,.39);if(_Linear>.5)water=pow(water,2.2);float aa=max(.05,fwidth(depth));color=lerp(color,water,smoothstep(-aa,aa,depth));}
                    else if(_Natural>.5&&_MapDetailWater>.5){float aa=max(1,fwidth(i.height));color=lerp(residentColor,color,smoothstep(-aa,aa,i.height));}
                    if(_MapDetailStyle<.5&&_MapDetailWater<.5&&waterSpacing<=_MapCoastSpacing)color=lerp(color,float3(.025,.045,.055),coast*.65);
                    light=1;
                }
                if(_Simulation>.5)
                {
                    float occupancy=smoothstep(.35,.65,i.human.y);
                    bool water=geographicWater?depth>0:(_Natural>.5||_SmallFeatures>.5)?i.height<0:i.human.x>.5;
                    float3 plain=water?float3(.55,.78,.9):float3(1,1,1);
                    if(_Linear>.5)plain=pow(plain,2.2);
                    color=lerp(plain,color*light,_SatelliteOpacity);
                    if(!water&&occupancy>0){bool selected=i.human.z>.5;float3 tint=selected?lerp(i.civicTint,float3(1,1,1),.3):i.civicTint;if(_Linear>.5)tint=pow(tint,2.2);color=lerp(color,tint,_OverlayOpacity*occupancy);}
                    return half4(color,1);
                }
                return half4(color*light,1);
            }
            ENDHLSL
        }
    }
}
