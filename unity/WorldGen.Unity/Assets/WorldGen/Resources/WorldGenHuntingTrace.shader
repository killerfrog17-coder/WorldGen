Shader "WorldGen/HuntingTrace"
{
    Properties{_VegetationSceneEnabled("World lighting",Float)=1}
    SubShader
    {
        Tags{"RenderType"="Transparent" "Queue"="AlphaTest+6" "RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Tags{"LightMode"="UniversalForward"} Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off Offset -1,-1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "WorldGenLighting.hlsl"
            #include "WorldGenVegetationScene.hlsl"
            float _WorldGenHuntingVision;
            struct A{float4 position:POSITION;float2 uv:TEXCOORD0;float2 detail:TEXCOORD1;float4 color:COLOR;};
            struct O{float4 position:SV_POSITION;float2 uv:TEXCOORD0;float3 world:TEXCOORD1;float2 detail:TEXCOORD2;float4 color:COLOR;};
            O vert(A i){O o;o.world=TransformObjectToWorld(i.position.xyz);o.position=TransformWorldToHClip(o.world);o.uv=i.uv;o.detail=i.detail;o.color=i.color;return o;}
            float Oval(float2 p,float2 center,float2 size){return 1-smoothstep(.84,1,length((p-center)/size));}
            float Toe(float2 p,float2 a,float2 b,float width)
            {float2 d=b-a;float t=saturate(dot(p-a,d)/dot(d,d));return 1-smoothstep(width*.65,width,length(p-a-d*t));}
            half4 frag(O i):SV_Target
            {
                float2 p=i.uv*2-1;int shape=(int)round(i.detail.x);float mark=0;
                if(shape==1)
                {
                    mark=Oval(p,float2(0,-.22),float2(.5,.48));
                    mark=max(mark,Oval(p,float2(-.55,.32),float2(.23,.28)));
                    mark=max(mark,Oval(p,float2(-.2,.57),float2(.23,.27)));
                    mark=max(mark,Oval(p,float2(.2,.57),float2(.23,.27)));
                    mark=max(mark,Oval(p,float2(.55,.32),float2(.23,.28)));
                }
                else if(shape==2)
                {mark=max(Oval(p,float2(-.27,.04),float2(.23,.78)),Oval(p,float2(.27,.04),float2(.23,.78)));}
                else if(shape==3)
                {mark=Oval(p,float2(0,.06),float2(.7,.78))*(1-Oval(p,float2(0,-.38),float2(.39,.53))*.72);}
                else if(shape==4)
                {
                    mark=Toe(p,float2(0,-.35),float2(0,.86),.085);
                    mark=max(mark,Toe(p,float2(0,-.28),float2(-.66,.47),.075));
                    mark=max(mark,Toe(p,float2(0,-.28),float2(.66,.47),.075));
                    mark=max(mark,Toe(p,float2(0,-.25),float2(.2,-.84),.06));
                }
                else if(shape==5)
                {mark=Oval(p,float2(0,-.06),float2(.3,.83));mark=max(mark,Oval(p,float2(.18,.64),float2(.14,.25)));}
                else if(shape==6)
                {mark=Oval(p,float2(0,-.04),float2(.76,.74));for(int toe=0;toe<3;toe++)mark=max(mark,Oval(p,float2((toe-1)*.39,.57),float2(.24,.28)));}
                else if(shape==7)
                {
                    mark=Oval(p,float2(.06,-.57),float2(.38,.31));
                    mark=max(mark,Oval(p,float2(-.08,-.05),float2(.31,.48)));
                    mark=max(mark,Oval(p,float2(0,.32),float2(.53,.30)));
                    for(int toe=0;toe<5;toe++)mark=max(mark,Oval(p,float2(-.39+toe*.19,.68-abs(toe-1)*.045),float2(.11,.14)));
                }
                float breakup=.88+.12*sin(p.x*29+p.y*17)*sin(p.y*31-p.x*9);
                float alpha=mark*i.color.a*breakup;clip(alpha-.008);
                Light sun=GetMainLight();half3 albedo=i.color.rgb;
                half3 color=albedo*(VegetationAmbient(float4(.12,.14,.17,1)).rgb+sun.color*(.2+.8*saturate(sun.direction.y)))*i.detail.y;
                if(i.color.b>i.color.r*1.2)
                {
                    // Compressed snow is a shaded depression, not green paint.
                    color=albedo*(VegetationAmbient(float4(.12,.14,.17,1)).rgb*1.35+sun.color*saturate(sun.direction.y))*i.detail.y*.70;
                    color*=1-.25*saturate(mark*(1-mark)*4);
                }
                color+=SecondaryCelestialLight(float3(0,1,0),albedo)*i.detail.y+CampDiffuseLight(i.world,float3(0,1,0),albedo);
                color=lerp(color,half3(.8,.48,.075),_WorldGenHuntingVision*.85);
                alpha=lerp(alpha,sqrt(alpha)*.92,_WorldGenHuntingVision);
                return half4(color,alpha);
            }
            ENDHLSL
        }
    }
}
