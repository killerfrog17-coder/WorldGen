Shader "WorldGen/Weather"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "WorldGenFog.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        TEXTURE3D(_WeatherNoise);SAMPLER(sampler_WeatherNoise);
        TEXTURE2D(_WeatherCloudTexture);SAMPLER(sampler_WeatherCloudTexture);
        TEXTURE2D(_WeatherConditions);SAMPLER(sampler_WeatherConditions);
        TEXTURE2D(_WeatherLayerField);SAMPLER(sampler_WeatherLayerField);
        TEXTURE2D(_PreviousWeatherConditions);SAMPLER(sampler_PreviousWeatherConditions);
        TEXTURE2D(_PreviousWeatherLayers);SAMPLER(sampler_PreviousWeatherLayers);
        TEXTURE2D_X_FLOAT(_WeatherDepthTexture);
        float4x4 _WeatherInvVP;
        float3 _WeatherCamera,_WeatherCenter,_WeatherEast,_WeatherNorth,_WeatherUp,_WeatherAnchor,_WeatherSun;
        float4 _WeatherLayers,_WeatherCover,_WeatherWind,_WeatherSunScreen,_WeatherEffects,_WeatherFieldRect,_WeatherShell,_WeatherWet,_WeatherFog;
        int _WeatherUseField,_WeatherCloudsEnabled,_WeatherCloudQuality,_WeatherSkyEffects;float _WeatherDust,_WeatherRainbowPotential;
        float4 _PreviousWeatherRect;float _WeatherFieldBlend;
        float3 _WeatherSunColor,_WeatherAmbient;float _WeatherRadius;int _WeatherDebugDepth;
        float DepthDistance(float2 uv)
        {
            float raw=SAMPLE_TEXTURE2D_X(_WeatherDepthTexture,sampler_PointClamp,uv).r;
            #if UNITY_REVERSED_Z
            if(raw<=.00000001)return 200000;
            #else
            if(raw>=.99999999)return 200000;
            #endif
            #if !UNITY_REVERSED_Z
            raw=lerp(UNITY_NEAR_CLIP_VALUE,1,raw);
            #endif
            // Surface fog uses ray length, not camera-forward depth. Treat its
            // opaque endpoint like open sky so clouds cannot trace hidden land.
            float distance=length(ComputeWorldSpacePosition(uv,raw,_WeatherInvVP)-_WeatherCamera);
            if(_WorldGenFogSkyHorizon.w>.5)
                distance=lerp(distance,200000,WorldGenStreamingFogOpacity(distance,_WorldGenFogSkyZenith.w));
            return distance;
        }
        float3 Ray(float2 uv)
        {
            #if UNITY_REVERSED_Z
            float depth=.0001;
            #else
            float depth=.9999;
            #endif
            return normalize(ComputeWorldSpacePosition(uv,depth,_WeatherInvVP)-_WeatherCamera);
        }
        float2 Sphere(float3 o,float3 d,float radius)
        {float b=dot(o,d),c=dot(o,o)-radius*radius,disc=b*b-c;if(disc<0)return float2(1,-1);float r=sqrt(disc);return float2(-b-r,-b+r);}
        float2 Shell(float3 o,float3 d,float bottom,float top)
        {
            float2 outer=Sphere(o,d,_WeatherRadius+top),inner=Sphere(o,d,_WeatherRadius+bottom);float a=max(0,outer.x),b=outer.y;
            if(inner.y>inner.x){if(inner.x>a)b=min(b,inner.x);else if(inner.y>a)a=inner.y;}return float2(a,b);
        }
        float3 NoisePosition(float3 p)
        {return _WeatherAnchor+_WeatherEast*(p.x-_WeatherWind.x)+_WeatherUp*p.y+_WeatherNorth*(p.z-_WeatherWind.y);}
        void WeatherAt(float3 p,out float4 weather,out float4 layers)
        {
            weather=float4(_WeatherCover.xy,_WeatherWet.xy);layers=float4(_WeatherLayers.xyz,_WeatherWet.w);
            if(_WeatherUseField>0)
            {
                float3 o=p-_WeatherCenter,geo=normalize(_WeatherEast*o.x+_WeatherUp*o.y+_WeatherNorth*o.z);
                float lon=atan2(geo.y,geo.x)*57.2957795,lat=asin(clamp(geo.z,-1,1))*57.2957795;
                float2 uv=(float2(fmod(lon-_WeatherFieldRect.x+720,360),lat-_WeatherFieldRect.y)+.5)/_WeatherFieldRect.zw;
                weather=SAMPLE_TEXTURE2D_LOD(_WeatherConditions,sampler_WeatherConditions,uv,0);
                layers=SAMPLE_TEXTURE2D_LOD(_WeatherLayerField,sampler_WeatherLayerField,uv,0);
                if(_WeatherFieldBlend<1)
                {
                    float2 oldUV=(float2(fmod(lon-_PreviousWeatherRect.x+720,360),lat-_PreviousWeatherRect.y)+.5)/_PreviousWeatherRect.zw;
                    weather=lerp(SAMPLE_TEXTURE2D_LOD(_PreviousWeatherConditions,sampler_PreviousWeatherConditions,oldUV,0),weather,_WeatherFieldBlend);
                    layers=lerp(SAMPLE_TEXTURE2D_LOD(_PreviousWeatherLayers,sampler_PreviousWeatherLayers,oldUV,0),layers,_WeatherFieldBlend);
                }
            }
            weather.x=max(weather.x,1-exp(-weather.z/.035));
            // Keep physical rain-column conditions even when volume rendering
            // is disabled. Clouds themselves have an independent render gate.
        }
        float CloudDensity(float3 p,float height,float4 weather,float4 layers,bool fine,float footprint)
        {
            if(weather.x<=.001||height<layers.x-layers.y*.09||height>layers.x+layers.y*1.09)return 0;
            float3 q=NoisePosition(p);
            // Large connected masses, nested billows, then edge erosion. Detail
            // changes the surface, not the spacing/number of whole cloud bodies.
            // Distant march intervals span more than one noise voxel. Filter the
            // existing volume slightly instead of sampling sharp layers at a
            // point; cap filtering so whole cloud bodies retain their shape.
            float bodyMip=clamp(log2(max(1,footprint/768)),0,1.5);
            float2 macro=SAMPLE_TEXTURE3D_LOD(_WeatherNoise,sampler_WeatherNoise,q/24576,bodyMip*.5).rg;
            float wet=(1-exp(-max(0,weather.z)/.08))*smoothstep(.1,.5,weather.x);
            float underside=layers.x+layers.y*(macro.r-.5)*.16;
            float thickness=layers.y*lerp(.78,1,macro.g);
            float h=(height-underside)/max(1,thickness);if(h<=0||h>=1)return 0;
            // The coverage macro has ~6km features. Letting it dominate a1km
            // layer merely extrudes flat islands. Model the cloud body in3D:
            // give the billow a height-normalized vertical coordinate, then
            // subtract Worley's web from low-density Perlin regions (Nubis).
            // 3500m extra phase across a layer gives a few rounded lobes rather
            // than repeating the same horizontal cut from bottom to top. Both
            // coordinates remain continuous across camera/field/tile changes.
            float3 radial=normalize(p-_WeatherCenter);
            float3 noiseUp=_WeatherEast*radial.x+_WeatherUp*radial.y+_WeatherNorth*radial.z;
            float3 shapeQ=q+noiseUp*((height-layers.x)/max(400,layers.y)*3500);
            float2 billow=SAMPLE_TEXTURE3D_LOD(_WeatherNoise,sampler_WeatherNoise,shapeQ/6144+float3(macro.r,macro.g,macro.r-macro.g)*.22,bodyMip).rg;
            float perlin=macro.r*.35+billow.r*.65,web=(1-billow.g)*.28;
            float shape=saturate((perlin-web)/max(.01,1-web));
            float body=pow(saturate((shape-lerp(.78,.18,weather.x))/.20),.7);
            // A rain-bearing interior belongs to this same volume. It keeps a
            // storm connected without painting a uniform flat gray underside.
            body=max(body,wet*(.48+.24*macro.r));
            float profile=smoothstep(0,.12,h)*(1-smoothstep(.58,1,h));
            float coarse=body*profile;
            // Erosion can only remove density. Empty coarse samples therefore
            // never need the two high-frequency volume reads (including shadow
            // and lighting probes). Keep the threshold below march admission.
            if(coarse<=.004)return 0;
            float erosion=.105;
            if(fine)
            {
                float mip=max(0,log2(max(1,distance(p,_WeatherCamera)/1800)));
                float2 detail=SAMPLE_TEXTURE3D_LOD(_WeatherNoise,sampler_WeatherNoise,q/768,mip).rg;
                float small=SAMPLE_TEXTURE3D_LOD(_WeatherNoise,sampler_WeatherNoise,q/288+float3(.3,.7,.1),mip).g;
                erosion=(1-saturate(detail.g*.65+detail.r*.15+small*.20))*.24;
            }
            return max(0,coarse-erosion*(1-wet*.4))*saturate(weather.x*3.2);
        }
        float Density(float3 p,float height,float footprint,out float4 weather,out float4 layers)
        {WeatherAt(p,weather,layers);return CloudDensity(p,height,weather,layers,true,footprint);}
        float3 CloudLight(float3 p,float height,float4 weather,float4 layers,float3 ray,out float3 ambient)
        {
            // Broad billow normals use the same volume without fine edge reads.
            // Fine erosion changes silhouette; it need not triple its texture
            // cost inside every lighting probe. Lighting is reused along the ray.
            float3 radial=normalize(p-_WeatherCenter);
            float epsilon=_WeatherCloudQuality<=1?110:65;
            float broad=CloudDensity(p,height,weather,layers,false,0);
            float3 gradient=float3(
                CloudDensity(p+float3(epsilon,0,0),height+radial.x*epsilon,weather,layers,false,0)-broad,
                CloudDensity(p+float3(0,epsilon,0),height+radial.y*epsilon,weather,layers,false,0)-broad,
                CloudDensity(p+float3(0,0,epsilon),height+radial.z*epsilon,weather,layers,false,0)-broad);
            float3 normal=-gradient*rsqrt(max(.000001,dot(gradient,gradient)));
            float sunUp=dot(_WeatherSun,radial);
            float nearD=CloudDensity(p+_WeatherSun*140,height+sunUp*140,weather,layers,false,0);
            float optical=nearD*660;
            if(_WeatherCloudQuality>=2)
                optical=nearD*140+CloudDensity(p+_WeatherSun*520,height+sunUp*520,weather,layers,false,0)*520;
            optical*=.007;
            float direct=exp(-optical),multiple=exp(-optical*.24)*.28;
            float phase=.55+.45*pow(saturate(dot(ray,_WeatherSun)*.5+.5),8);
            float dark=saturate(weather.x*weather.x*.15+(1-exp(-weather.z/3))*.55+weather.w*.15);
            float skyFacing=saturate(dot(normal,normalize(radial+_WeatherSun*.5))*.5+.5);
            float sideFacing=saturate(dot(normal,normalize(_WeatherSun-radial*sunUp+radial*.15))*.5+.5);
            float heightFraction=saturate((height-layers.x)/max(1,layers.y));
            // Dense interiors retain a cool sky fill and visibly darker bases;
            // sunlit sides remain bright without luminous transparent fog.
            ambient=_WeatherAmbient*lerp(1,.72,dark)*(.42+.34*skyFacing+.24*heightFraction);
            float relief=.40+.60*sideFacing;
            return _WeatherSunColor*_WeatherCover.w*(direct*phase+multiple)*relief*lerp(1,.72,dark);
        }
        float3 RainSpectrum(float t)
        {return float3(exp(-pow((t-.91)*3.1,2)),exp(-pow((t-.51)*4.2,2)),exp(-pow((t-.12)*4.1,2)));}
        half4 CloudFrag(Varyings input):SV_Target
        {
            float2 uv=input.texcoord;float3 ray=Ray(uv),o=_WeatherCamera-_WeatherCenter;float limit=min(120000,DepthDistance(uv));
            float bottom=_WeatherUseField>0?_WeatherShell.x:_WeatherLayers.x,top=_WeatherUseField>0?_WeatherShell.y:_WeatherLayers.x+_WeatherLayers.y;
            // Include the perturbed underside/top instead of clipping it into a plane.
            float padding=(top-bottom)*.09;bottom-=padding;top+=padding;
            float2 interval=Shell(o,ray,bottom,top);interval.y=min(interval.y,limit);
            float3 color=0;float transmission=1;int steps=(int)_WeatherCover.z;
            float observerAir=exp(-max(0,length(o)-_WeatherRadius)/8000);
            float3 cloudAir=WorldGenFogSkyColor(ray,_WeatherAmbient);
            if(interval.y>interval.x&&_WeatherCloudsEnabled>0&&(_WeatherUseField>0||_WeatherCover.x>.01))
            {
                float span=interval.y-interval.x;
                float3 cachedAmbient=_WeatherAmbient,cachedSun=0;float lastLight=-1000000;int lightCount=0;
                int lightBudget=_WeatherCloudQuality<=1?2:_WeatherCloudQuality==2?3:4;
                for(int k=0;k<72;k++)
                {
                    if(k>=steps||transmission<.025)break;
                    // Concentrate samples near the observer; a uniform120km march
                    // could step completely over the cloud directly overhead.
                    float a=(float)k/steps,b=(float)(k+1)/steps;
                    float start=span*a*a,stepM=span*(b*b-a*a);
                    // There is no temporal reconstruction in this renderer.
                    // Midpoints plus density-footprint filtering avoid exposing
                    // spatial jitter as diagonal noise on smooth cloud faces.
                    float t=interval.x+start+.5*stepM;float3 p=_WeatherCamera+ray*t;float h=length(p-_WeatherCenter)-_WeatherRadius;
                    float4 weather,layers;float density=Density(p,h,stepM,weather,layers);if(density<.005)continue;
                    if(lightCount==0||(lightCount<lightBudget&&t-lastLight>350&&transmission>.2))
                    {cachedSun=CloudLight(p,h,weather,layers,ray,cachedAmbient);lastLight=t;lightCount++;}
                    // Cache slowly varying shadow/normal terms, never the entry
                    // sample's density. Latching powder at its first tiny value
                    // quantized whole opaque clouds into march-index contours.
                    float powder=1-exp(-density*7);
                    float3 light=_WeatherDebugDepth==3?_WeatherAmbient*.55+_WeatherSunColor*_WeatherCover.w*.4:cachedAmbient+cachedSun*lerp(.35,1,powder);
                    // Clouds are composited after the scene's air perspective.
                    // Apply it here too: distant bases must not retain the same
                    // dark contrast as nearby clouds all the way to the horizon.
                    light=lerp(cloudAir,light,exp(-t*.000045*observerAir));
                    float alpha=1-exp(-density*stepM*.0038);color+=transmission*alpha*light;transmission*=1-alpha;
                }
            }
            float highBase=_WeatherUseField>0?9500:_WeatherLayers.z;
            float2 high=Shell(o,ray,highBase,highBase+450);high.y=min(high.y,limit);
            if(high.y>high.x&&_WeatherCloudsEnabled>0)
            {
                float3 p=_WeatherCamera+ray*(high.x+high.y)*.5;float4 weather,layers;WeatherAt(p,weather,layers);
                float3 q=NoisePosition(p);q.xz=float2(q.x*.25+q.z*.25,q.z*2);
                float n=SAMPLE_TEXTURE3D_LOD(_WeatherNoise,sampler_WeatherNoise,q/16384,0).r;
                float detail=SAMPLE_TEXTURE3D_LOD(_WeatherNoise,sampler_WeatherNoise,(q+float3(800,1800,2100))/8192,0).r;
                float alpha=smoothstep(.58-weather.y*.15,.8,n*.75+detail*.25)*weather.y*.5;
                color+=transmission*alpha*(_WeatherAmbient+_WeatherSunColor*.6*_WeatherCover.w);transmission*=1-alpha;
            }
            // Spatial rain/snow curtains below their actual cloud columns, including distant storms.
            float2 rainShell=Sphere(o,ray,_WeatherRadius+max(top,_WeatherLayers.x+_WeatherLayers.y));
            float rainLimit=min(limit,max(0,rainShell.y)),span=max(0,rainLimit-300),optical=0,curtainDark=0;
            float cameraAltitude=length(o)-_WeatherRadius;
            float nearBelow=1-smoothstep(_WeatherLayers.x,_WeatherLayers.x+200,cameraAltitude);
            float rainColumn=(1-exp(-max(0,_WeatherWet.z)/.6))*min(limit,300)*nearBelow;
            if((_WeatherFog.z>0||_WeatherRainbowPotential>.001)&&span>0)for(int j=0;j<6;j++)
            {
                // Near-biased integration still uses exactly six field queries.
                // Uniform120km samples could all lie above nearby rain columns.
                float a=j/6.0,b=(j+1)/6.0,stepM=span*(b*b-a*a);
                float3 p=_WeatherCamera+ray*(300+span*(a*a+b*b)*.5);float4 weather,layers;WeatherAt(p,weather,layers);
                float altitude=length(p-_WeatherCenter)-_WeatherRadius;
                float below=(1-smoothstep(layers.x,layers.x+200,altitude))*smoothstep(.1,.5,weather.x),snow=min(weather.z,layers.w);
                curtainDark=max(curtainDark,saturate((1-exp(-weather.z/3))*.8+weather.w*.2)*below);
                optical+=(.0014*pow(max(0,weather.z-snow),.85)+.0045*pow(max(0,snow),.8))*below*stepM*_WeatherFog.z;
                rainColumn+=(1-exp(-max(0,weather.z-snow)/.6))*below*stepM;
            }
            float rainTransmission=exp(-min(30,optical));float3 mist=_WeatherAmbient*.55+_WeatherSunColor*_WeatherCover.w*.28*lerp(1,.45,curtainDark);
            color=color*rainTransmission+mist*(1-rainTransmission);transmission*=rainTransmission;
            if(_WeatherRainbowPotential>.001&&rainColumn>0&&dot(ray,normalize(o))>0)
            {
                // Droplets scatter sunlight toward the observer in front of the
                // rain cloud. A skybox bow would incorrectly be hidden behind it.
                float mu=dot(ray,-_WeatherSun),spectrum=(.76604444-mu)/(.76604444-.74314483);
                float edge=smoothstep(-.12,.08,spectrum)*(1-smoothstep(.92,1.12,spectrum));
                float rainPresence=1-exp(-rainColumn/1200);
                float primary=edge*_WeatherRainbowPotential*rainPresence;
                float3 bow=RainSpectrum(spectrum)*primary;float bowAmount=primary;
                if(_WeatherSkyEffects>=2)
                {
                    float secondary=(.64278761-mu)/(.64278761-.60181502);
                    float outer=smoothstep(-.1,.1,secondary)*(1-smoothstep(.9,1.1,secondary));
                    float strength=outer*_WeatherRainbowPotential*rainPresence*.16;
                    bow+=RainSpectrum(1-secondary)*strength;bowAmount+=strength;
                }
                float alpha=saturate(bowAmount*.12);
                color=color*(1-alpha)+bow*(.18+.45*_WeatherCover.w)*.12;
                transmission*=1-alpha;
            }
            // Premultiplied scatter plus transmittance, composited before particles.
            return half4(color,1-transmission);
        }
        float OpenSky(float2 uv)
        {if(any(uv<0)||any(uv>1))return 0;
            return step(199999,DepthDistance(uv));
        }
        half4 CompositeFrag(Varyings input):SV_Target
        {
            float2 uv=input.texcoord;float3 scene=SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,uv).rgb;
            float sceneDistance=DepthDistance(uv);
            if(_WeatherDebugDepth==1)return half4(saturate(sceneDistance/20000).xxx,1);
            float divisor=_WeatherCloudQuality<=1?4:_WeatherCloudQuality==2?3:2;
            float2 pixel=divisor/_ScreenParams.xy;
            float neighborWeight=_WeatherCloudQuality<=1?.13:.07;
            float4 cloud=SAMPLE_TEXTURE2D(_WeatherCloudTexture,sampler_WeatherCloudTexture,uv)*(1-4*neighborWeight);
            cloud+=(SAMPLE_TEXTURE2D(_WeatherCloudTexture,sampler_WeatherCloudTexture,uv+float2(pixel.x,0))+SAMPLE_TEXTURE2D(_WeatherCloudTexture,sampler_WeatherCloudTexture,uv-float2(pixel.x,0))+SAMPLE_TEXTURE2D(_WeatherCloudTexture,sampler_WeatherCloudTexture,uv+float2(0,pixel.y))+SAMPLE_TEXTURE2D(_WeatherCloudTexture,sampler_WeatherCloudTexture,uv-float2(0,pixel.y)))*neighborWeight;
            if(_WeatherDebugDepth==2)return half4(cloud.aaa,1);
            if(sceneDistance<300)cloud=0;scene=scene*(1-cloud.a)+cloud.rgb;
            // Full-resolution near rain and shallow ground fog avoid low-resolution foreground halos.
            if(_WeatherFog.z>0)
            {
                float3 ray=Ray(uv),o=_WeatherCamera-_WeatherCenter;float distance=min(120000,sceneDistance);
                float h0=max(0,length(o)-_WeatherRadius-_WeatherFog.y),h1=max(0,length(o+ray*distance)-_WeatherRadius-_WeatherFog.y);
                float dh=h1-h0,integral=abs(dh)<.01?exp(-h0/80):80*(exp(-h0/80)-exp(-h1/80))/dh;
                float nearRain=(.0014*pow(max(0,_WeatherWet.z),.85)+.0045*pow(max(0,_WeatherWet.w),.8))*min(distance,300)*(1-smoothstep(_WeatherLayers.x,_WeatherLayers.x+200,length(o)-_WeatherRadius))*smoothstep(.1,.5,_WeatherCover.x);
                float optical=(_WeatherFog.x*.018*max(0,integral)*distance+nearRain)*_WeatherFog.z;
                float dark=saturate((1-exp(-_WeatherWet.x/3))*.8+_WeatherWet.y*.2);
                float3 mist=_WeatherAmbient*.55+_WeatherSunColor*_WeatherCover.w*.28*lerp(1,.45,dark);scene=lerp(mist,scene,exp(-min(30,optical)));
            }
            if(_WeatherDust>.001&&_WeatherFog.z>0)
            {
                // The caller admits blowing dust only on suitable dry exposed
                // ground in enough wind. This is a shallow wind-advected aerosol
                // layer, not a brown filter painted over every desert sky.
                float3 ray=Ray(uv),o=_WeatherCamera-_WeatherCenter;float distance=min(120000,sceneDistance);
                float scaleHeight=lerp(35,220,_WeatherDust);
                float h0=max(0,length(o)-_WeatherRadius-_WeatherFog.y),h1=max(0,length(o+ray*distance)-_WeatherRadius-_WeatherFog.y);
                float dh=h1-h0,integral=abs(dh)<.01?exp(-h0/scaleHeight):scaleHeight*(exp(-h0/scaleHeight)-exp(-h1/scaleHeight))/dh;
                float3 p=_WeatherCamera+ray*min(distance*.4,3000),q=NoisePosition(p);
                float broad=SAMPLE_TEXTURE3D_LOD(_WeatherNoise,sampler_WeatherNoise,q/3600,1).r;
                float sheets=SAMPLE_TEXTURE3D_LOD(_WeatherNoise,sampler_WeatherNoise,q/750,1).r;
                float modulation=.68+.23*broad+.24*sheets;
                float optical=(_WeatherDust*_WeatherDust*.012+_WeatherDust*.0002)*max(0,integral)*distance*modulation*_WeatherFog.z;
                float3 dustLight=(_WeatherAmbient*.72+_WeatherSunColor*_WeatherCover.w*.40)*float3(1.08,.83,.57);
                scene=lerp(dustLight,scene,exp(-min(30,optical)));
            }
            float2 sun=_WeatherSunScreen.xy,delta=(uv-sun)*float2(_ScreenParams.x/_ScreenParams.y,1);
            float sourceOpen=OpenSky(sun)*(1-SAMPLE_TEXTURE2D(_WeatherCloudTexture,sampler_WeatherCloudTexture,saturate(sun)).a)*_WeatherSunScreen.z*_WeatherSunScreen.w;
            if(sourceOpen>.001&&max(_WeatherEffects.x,_WeatherEffects.y)>.001)
            {
                float d=length(delta);float corona=(exp(-d*28)*.08+exp(-d*7)*.008)*_WeatherEffects.x;
                float rays=0;if(_WeatherEffects.y>.001)for(int k=1;k<=8;k++){float2 p=lerp(uv,sun,k/9.0);rays+=OpenSky(p)*(1-SAMPLE_TEXTURE2D(_WeatherCloudTexture,sampler_WeatherCloudTexture,p).a);}
                scene+=_WeatherSunColor*sourceOpen*(corona+rays*.0018*_WeatherEffects.y*exp(-d*2));
            }
            scene*= _WeatherEffects.z;scene=lerp(scene,1,saturate((_WeatherEffects.z-1)*.12));scene+=_WeatherEffects.w*.35;
            return half4(scene,1);
        }
        ENDHLSL
        Pass
        {
            Name "Cloud volume"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment CloudFrag
            ENDHLSL
        }
        Pass
        {
            Name "Weather composite"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment CompositeFrag
            ENDHLSL
        }
    }
}
