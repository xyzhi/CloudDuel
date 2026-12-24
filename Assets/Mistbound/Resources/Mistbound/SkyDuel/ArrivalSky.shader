Shader "Mistbound/Arrival Sky" {
 Properties { _Dawn("Daylight",Range(0,1))=0 }
 SubShader {
    Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
    Cull Off ZWrite Off
    Pass {
        CGPROGRAM
        #pragma target 3.0
        #pragma vertex vert
        #pragma fragment frag
        #include "UnityCG.cginc"
        float _Dawn;
        struct Data { float4 pos:SV_POSITION; float3 ray:TEXCOORD0; };
        Data vert(appdata_base v){
            Data o;o.pos=UnityObjectToClipPos(v.vertex);o.ray=v.vertex.xyz;return o;
        }
        float hash(float2 p){
            float3 v=frac(p.xyx*float3(.1031,.1030,.0973));
            v+=dot(v,v.yzx+33.33);
            return frac((v.x+v.y)*v.z);
        }
        float noise(float2 p){
            float2 q=floor(p),f=frac(p);
            f=f*f*(3-2*f);
            return lerp(lerp(hash(q),hash(q+float2(1,0)),f.x),
                        lerp(hash(q+float2(0,1)),hash(q+1),f.x),f.y);
        }
        half4 frag(Data i):SV_Target{
            float3 d=normalize(i.ray);
            float2 p=4*d.xz/(.12+abs(d.y))+float2(_Time.y*.042,0);
            float layer=noise(p)*.52+noise(p*2.14)*.28+noise(p*4.75)*.14+noise(p*9)*.06;
            float clouds=smoothstep(.26,.77,layer);
            float3 zenith=lerp(float3(.054,.15,.31),float3(.18,.55,.85),_Dawn);
            float3 edge=lerp(float3(.44,.63,.74),float3(.77,.91,.95),_Dawn);
            float3 color=lerp(edge,zenith,saturate(d.y*2.4));
            color=lerp(color,float3(1,.94,.81),clouds*.47*smoothstep(.0,.18,d.y));
            float3 sea=lerp(float3(.12,.31,.49),float3(.87,.95,1),clouds);
            color=lerp(color,sea,smoothstep(0,.42,-d.y));
            float sun=saturate(dot(d,normalize(float3(-.95,.28,-.46))));
            color+=float3(1,.8,.48)*(.46*pow(sun,31)+pow(sun,1500));
            #ifndef UNITY_COLORSPACE_GAMMA
            color=GammaToLinearSpace(saturate(color));
            #endif
            // Match the mist around the bottom of distant spires on downward passes.
            float fogBank=lerp(.91,.71,smoothstep(.2,.84,-d.y));
            color=lerp(color,float3(.64,.79,.89),fogBank*(1-_Dawn)*smoothstep(.02,.2,-d.y));
            return half4(color,1);
        }
        ENDCG
    }
 }
}
