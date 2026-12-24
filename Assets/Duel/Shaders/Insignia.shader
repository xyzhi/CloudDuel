Shader "Cloud Duel/Insignia"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture",2D)="white"{}
        _Mode ("Mode",Float)=0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest Always
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            float _Mode;
            V vert(appdata_full v)
            {
                V o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = (v.texcoord.xy-.5)*2;
                o.color = v.color;
                return o;
            }
            float edgeBand(float d, float w, float aa) { return 1-smoothstep(w,w+aa,abs(d)); }
            half4 frag(V i):SV_Target
            {
                float2 p=i.uv;
                float r=length(p);
                float aa=max(.001,fwidth(p.y));
                float x=abs(p.x),y=abs(p.y);
                float3 gold=float3(1,.833,.48);
                if (_Mode<.5)
                {
                    float diamond=x+y;
                    float fill=.77*(1-smoothstep(.89,.92,diamond));
                    float blade=max(x-min(.069,(.77-p.y)*.23),-.2-p.y);
                    float guard=max(x-.32,abs(p.y+.22-x*x*1.63)-.029);
                    float grip=max(x-.03,abs(p.y+.39)-.16);
                    float gem=x+abs(p.y+.59)-.085;
                    float sword=1-smoothstep(0,aa,min(min(blade,guard),min(grip,gem)));
                    float trim=edgeBand(diamond-.9,.02,aa)+.53*edgeBand(diamond-.753,.005,aa);
                    trim+=.64*edgeBand(r-.553,.006,aa)*smoothstep(.155,.28,x);
                    trim+=1-smoothstep(.097,.124,abs(x-.69)+y);
                    float3 light=lerp(gold,float3(1,1,.88),.59+.39*sin(p.y*6+_Time.y));
                    return half4(float3(.01,.08,.146)*fill+light*sword+trim*gold,
                        saturate(fill+sword+trim))*i.color.a;
                }
                if (_Mode<1.5)
                {
                    // Fine gilded lines with a central four-pointed jade clasp.
                    float q=abs(p.x);
                    float wing=exp(-q*3.14);
                    float diamond=q*30+y;
                    float ink=edgeBand(y,.018,aa)*step(.034,q)*(1-q);
                    ink+=edgeBand(diamond-.7,.046,aa)+.89*(1-smoothstep(.3,.4,diamond));
                    ink+=1-smoothstep(.115,.235,abs(q-.043)*26+y);
                    return half4(gold*ink+wing*exp(-y*3)*.14,saturate(ink))*i.color.a;
                }
                if (_Mode<2.5)
                {
                    float diamond=x+y;
                    float alpha=edgeBand(diamond-.83,.068,aa)+1-smoothstep(.47,.56,diamond);
                    return half4(i.color.rgb*alpha, saturate(alpha))*i.color.a;
                }
                float t=_Time.y;
                float a=atan2(p.y,p.x+.00001);
                float seal=edgeBand(r-.73,.01,aa)+.6*edgeBand(r-.88,.003,aa);
                seal+=edgeBand(abs(r-.814)+.26*abs(cos(a*3-t))-.08,.012,aa);
                float ripple=frac(.64*t);
                seal+=edgeBand(r-.56-ripple*.36,.02,aa)*(1-ripple);
                return half4(gold*seal,saturate(seal))*i.color.a;
            }
            ENDCG
        }
    }
}
