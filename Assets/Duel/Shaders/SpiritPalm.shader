Shader "Cloud Duel/Spirit Palm"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Aura", Color) = (0.07,0.64,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off Cull Off ZTest Always
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct V { float4 pos:SV_POSITION; float2 p:TEXCOORD0; float4 color:COLOR; };
            float4 _Color, _Energy;
            float4 _Joint[21];

            V vert(appdata_full v)
            {
                V o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.p = (v.texcoord.xy-.5)*480;
                o.color = v.color * _Color;
                return o;
            }

            float capsule(float2 p,float2 a,float2 b,float r,float s)
            {
                float2 ba=b-a;
                float h=saturate(dot(p-a,ba)/max(.001,dot(ba,ba)));
                return length(p-a-h*ba)-lerp(r,s,h);
            }
            float merge(float a,float b,float k)
            {
                float h=saturate(.5+.5*(b-a)/k);
                return lerp(b,a,h)-k*h*(1-h);
            }
            half4 frag(V i):SV_Target
            {
                float unit=max(1,_Energy.x);
                float2 p=i.p;
                float2 wrist=_Joint[0].xy;
                float2 middle=_Joint[9].xy;
                float2 base=lerp(wrist,middle,.2);
                float2 cuff=wrist+.52*(wrist-middle);
                float2 up=normalize(middle-wrist+float2(.001,0));
                float width=clamp(length(_Joint[5].xy-_Joint[17].xy)/unit,.42,1.15);
                float d=capsule(p,cuff,base,.195*unit,.27*unit);
                float2 side=normalize(_Joint[17].xy-_Joint[5].xy+float2(.001,0));
                // Overlapping tapered metacarpals form a continuous, translucent palm.
                [unroll] for (int f=0;f<4;f++)
                {
                    float2 knuckle=_Joint[5+4*f].xy;
                    float2 heel=base+side*((f-1.5)*.095*width*unit);
                    d=merge(d,capsule(p,heel,knuckle,unit*.189,unit*.148),unit*.115);
                }
                d=merge(d,capsule(p,wrist,_Joint[2].xy,.19*unit,.157*unit),.145*unit);
                [unroll] for (int digit=0;digit<5;digit++)
                {
                    int j=1+digit*4;
                    float radius=unit*(digit==0?.13:(digit==4?.087:.105));
                    float f1=capsule(p,_Joint[j].xy,_Joint[j+1].xy,1.04*radius,radius*.9);
                    float f2=capsule(p,_Joint[j+1].xy,_Joint[j+2].xy,radius*.92,radius*.79);
                    float f3=capsule(p,_Joint[j+2].xy,_Joint[j+3].xy,radius*.79,radius*.72);
                    d=merge(d,merge(f1,merge(f2,f3,radius*.3),radius*.24),radius*.45);
                }
                float rim=exp(-abs(d)*.36);
                float face=1-smoothstep(-1.3,1.3,d);
                float aura=exp(-max(0,d)*.091);
                float fade=smoothstep(-.1*unit,.65*unit,dot(p-cuff,up));
                float2 q=p/unit;
                float r=length(q);
                float a=atan2(q.y,q.x+.00001);
                float pulse=.5+.5*sin(_Time.y*5);
                float glyph=1-smoothstep(.008,.027,abs(r-.153));
                glyph+=1-smoothstep(.011,.031,abs(abs(q.x)+abs(q.y)-.077));
                glyph+=1-smoothstep(.003,.021,abs(r-.229)+.14*step(.37,abs(cos(3*a+_Time.y*2))));
                float current=cos(dot(p,up)*.17+_Time.y*3+2*sin(dot(p,side)*.12));
                float ripple=(.5+.5*current)*(.45+.55*current)*face;
                float alpha=(face*.46+rim*.57+.19*aura+.34*glyph)*fade;
                float3 color=i.color.rgb;
                float3 body=color*(.40*face+.3*aura+.095*ripple);
                body+=lerp(color,1,.71)*rim*.81;
                body+=float3(.89,.97,1)*glyph*(.83+.24*pulse);
                body+=color*.36*exp(-r*3);
                if (_Energy.y>.5)
                {
                    float ring=frac(_Time.y*1.28);
                    float push=(1-smoothstep(.009,.042,abs(r-.26-ring*.43)))*(1-ring);
                    body+=float3(1,.81,.45)*push;
                    alpha+=push*.55;
                }
                float crop=1-smoothstep(224,240,max(abs(p.x),abs(p.y)));
                return half4(body*fade,saturate(alpha))*i.color.a*crop;
            }
            ENDCG
        }
    }
}
