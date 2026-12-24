Shader "Mistbound/Sky Duel Mist"
{
    Properties { _Water ("Waterfall", Range(0,1)) = 0 }
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Water;
            struct Data { float4 pos:SV_POSITION; half3 tint:COLOR; float2 uv:TEXCOORD0; };
            Data vert(appdata_full v) {
                Data o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.tint=v.color.rgb;
                o.uv=v.texcoord.xy-float2(2,0);
                return o;
            }
            half4 frag(Data i):SV_Target {
                float2 d=i.uv*2-1;
                float fog=saturate(1-dot(d,d));
                float streak=.75+.17*sin(i.uv.y*44-_Time.y*7);
                float fall=streak*(1-smoothstep(.42,1,i.uv.y));
                half3 color=i.tint;
                #ifndef UNITY_COLORSPACE_GAMMA
                color=GammaToLinearSpace(color);
                #endif
                return half4(color,lerp(.48*fog*fog,fall,_Water));
            }
            ENDCG
        }
    }
}
