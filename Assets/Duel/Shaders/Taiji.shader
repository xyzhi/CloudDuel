Shader "Cloud Duel/Taiji"
{
    Properties { _Strength ("Manifestation",Range(0,1)) = 1 }
    SubShader
    {
        Tags { "Queue"="Transparent+26" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float _Strength;
            struct V { float4 pos:SV_POSITION; float2 p:TEXCOORD0; };
            V vert(appdata_base v)
            {
                V o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.p=(v.texcoord.xy-.5)*2.58;
                return o;
            }
            float band(float d,float w,float aa) { return 1-smoothstep(w,w+aa,abs(d)); }
            half4 frag(V i):SV_Target
            {
                float t=_Time.y;
                float s,c;
                sincos(t*.42,s,c);
                float2 p=mul(float2x2(c,-s,s,c),i.p);
                float r=length(p),a=atan2(p.y,p.x+.00001);
                float aa=max(.001,fwidth(r));
                float left=length(p+float2(.5,0));
                float right=length(p-float2(.5,0));
                // The two opposite half circles meet on the horizontal diameter.
                float boundary=p.y>0?left-.5:.5-right;
                float edge=min(abs(boundary),r);
                float eye=min(left,right);
                float yin=smoothstep(-aa,aa,boundary);
                float dotFill=1-smoothstep(.105-aa,.105+aa,eye);
                yin=lerp(yin,1-yin,dotFill);
                float3 red=float3(1,.16,.045);
                float3 blue=float3(.03,.55,1);
                float3 hue=lerp(red,blue,yin);
                float disk=1-smoothstep(.99,1,r);
                float light=exp(-10*edge)+.48*exp(-14*abs(r-.96));
                float3 ink=lerp(float3(.27,.019,.015),float3(.02,.09,.28),yin);
                float swirl=.5+.5*sin(20*r+2*sin(a*4)+t*2.3);
                float3 body=ink*.69+hue*(.22+.21*light+.13*swirl+.47*dotFill);
                float gold=band(boundary,.003,aa)*disk+band(eye-.112,.005,aa);
                gold+=band(r-.993,.006,aa)+.71*band(r-1.036,.002,aa);
                float k=abs(frac((a+t*.23)*1.27324+.5)-.5);
                float marks=band(abs(r-1.113)+k*.45-.058,.004,aa);
                marks+=band(r-1.192,.003,aa)+step(.89,cos(64*a-2*t))*band(r-1.206,.017,aa);
                float3 filigree=float3(1,.85,.49)*gold+float3(.51,.96,1)*marks;
                float halo=exp(-15*abs(r-1.03));
                float alpha=disk*(.62+.15*light)+gold+.63*marks+.13*halo;
                return half4(body*disk+filigree+halo*.14,saturate(alpha))*_Strength;
            }
            ENDCG
        }
    }
}
