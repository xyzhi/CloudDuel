Shader "Cloud Duel/Spirit Orb"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture",2D)="white"{}
        _Fire ("Crimson",Float)=0
        _Focus ("Highlight",Float)=0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend One OneMinusSrcAlpha
        ZWrite Off Cull Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct V { float4 pos:SV_POSITION; float2 p:TEXCOORD0; half4 color:COLOR; };
            float _Fire, _Focus;
            V vert(appdata_full v)
            {
                V o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.p=(v.texcoord.xy-.5)*2;
                o.color=v.color;
                return o;
            }
            float band(float d,float w,float aa) { return 1-smoothstep(w,w+aa,abs(d)); }
            half4 frag(V i):SV_Target
            {
                float2 p=i.p;
                float r=length(p), angle=atan2(p.y,p.x+.000001);
                float aa=max(.006,fwidth(r));
                float t=_Time.y;
                float light=.5+.5*sin(t*3.7);
                if(_Focus>.5)
                {
                    float s=angle-t*.47;
                    float arcs=band(r-.728,.008,aa)*smoothstep(.22,.3,abs(cos(s*2)));
                    arcs+=.75*band(r-.78,.002,aa)*smoothstep(.56,.59,abs(sin(s*2)));
                    float diamond=abs(r-.736)+.55*abs(sin(angle*2));
                    arcs+=1-smoothstep(.093,.11,diamond);
                    float halo=exp(-11*abs(r-.625));
                    arcs+=halo*(.54+.38*light);
                    float ripple=frac(t*.92);
                    arcs+=band(r-.66-.32*ripple,.009,aa)*(1-ripple)*.64;
                    float3 hue=lerp(float3(1,.59,.13),float3(1,.96,.71),saturate(arcs));
                    return half4(hue*arcs,saturate(arcs*.89))*i.color.a;
                }
                float3 deep=lerp(float3(.012,.052,.21),float3(.35,.012,.034),_Fire);
                float3 azure=lerp(float3(.02,.51,.96),float3(1,.15,.09),_Fire);
                float3 pearl=lerp(float3(.65,.98,1),float3(1,.87,.63),_Fire);
                float q=r/.615;
                float face=1-smoothstep(.615-aa,.615+aa,r);
                float edge=pow(saturate(q),3);
                float caustic=smoothstep(.12,.85,saturate(-p.y*2))*smoothstep(.47,.9,q);
                float3 tint=lerp(deep,azure,.14+.34*edge+.37*caustic);
                float strip=exp(-abs(r-.484)*22)*(.5+.5*sin(angle*3+t*1.4))*.45;
                float3 body=tint+strip*azure;
                float rim=band(r-.611,.009,aa)+.54*band(r-.547,.003,aa);
                float sparkle=exp(-10*length((p-float2(-.26,.37))*float2(1.2,1.7)));
                float glow=exp(-10*abs(r-.61))*(1-smoothstep(.85,1,r));
                float glint=pow(saturate(cos(angle-t*1.34)),18)*band(r-.563,.016,.04);
                float alpha=face*.87+.28*glow+.52*rim;
                float3 color=body*face*.9+azure*glow*.49+pearl*(rim*.85+sparkle+glint);
                return half4(color,saturate(alpha))*i.color.a;
            }
            ENDCG
        }
    }
}
