Shader "Mistbound/Air Sigil" {
 Properties {
    _Tint("Light", Color)=(1,1,1,1)
    _Phase("Mode, time, gain, seed", Vector)=(0,0,1,0)
 }
 SubShader {
    Tags { "Queue"="Transparent+30" "RenderType"="Transparent" "IgnoreProjector"="True" }
    Blend One OneMinusSrcAlpha
    ZWrite Off Cull Off
    Pass {
        CGPROGRAM
        #pragma target 3.0
        #pragma vertex vert
        #pragma fragment frag
        #include "UnityCG.cginc"
        struct V {float4 pos:SV_POSITION; float2 uv:TEXCOORD0;};
        V vert(appdata_base i){
            V o;o.pos=UnityObjectToClipPos(i.vertex);o.uv=i.texcoord.xy*2-1;return o;
        }
        float4 _Tint, _Phase;
        float band(float d,float w,float aa){
            return 1-smoothstep(w,w+aa,abs(d));
        }
        float repeatAngle(float a,float n){
            return abs(frac(a*n+.5)-.5)*2;
        }
        half4 frag(V i):SV_Target{
            float2 p=i.uv;
            float r=length(p),a=atan2(p.y,p.x+.000001)*.15915494;
            float t=_Phase.y,mode=_Phase.x;
            float aa=max(fwidth(r),.001);
            if(mode>7.5){
                // A tapered double edge, swept guard, wrapped hilt and pommel.
                float x=p.x,y=abs(p.y);
                float width=(.27-.07*x)*saturate((1-x)*2.6);
                float steel=max(y-width,-x-.46);
                float guard=max(abs(x+.46-.17*y*y)-(.071-.046*y),y-.93);
                float grip=max(y-.11,abs(x+.68)-.22);
                float pommel=length(float2((x+.9)*2.7,y))-.195;
                float sdf=min(min(steel,guard),min(grip,pommel));
                float feather=clamp(fwidth(sdf),.012,.14);
                float alpha=1-smoothstep(-.008,feather,sdf);
                float3 rim=_Phase.w>.5?float3(.02,.09,.38):float3(.52,.085,.025);
                float3 light=_Phase.w>.5?float3(.67,.98,1):float3(1,.94,.57);
                float3 hue=lerp(rim,_Tint.rgb,smoothstep(.01,.13,-sdf));
                float hot=max(1-smoothstep(.02,.11,y),1-smoothstep(.003,.04,abs(x+.46-.17*y*y)));
                hue=lerp(hue,light,hot*smoothstep(.002,.045,-sdf));
                return half4(hue*alpha,alpha);
            }
            // The leading crescent and its trailing filaments need silhouette contrast even on lit clouds.
            bool blade=mode>3.5&&mode<4.5;
            if(blade||mode>6.5){
                float d,weight,edge;
                if(blade){
                    float tip=saturate(p.y*1.21+.09);
                    d=abs(r-.72)/(.049+.085*tip);
                    weight=tip*(1-smoothstep(.88,1,r));
                    edge=min(.53,aa*6);
                }else{
                    float head=saturate(.5+p.x*.5);
                    d=abs(p.y)/(.11+.38*head);
                    weight=smoothstep(0,.57,head)*(1-smoothstep(.92,1,head));
                    edge=min(.66,fwidth(p.y)*1.53);
                }
                float alpha=saturate(weight*_Phase.z)*(1-smoothstep(.82,1.23+edge,d));
                float3 rim=_Phase.w>.5?float3(.006,.03,.20):float3(.39,.027,.008);
                float3 body=_Phase.w>.5?float3(.085,.47,.97):float3(.99,.30,.065);
                float3 hot=_Phase.w>.5?float3(.69,1,1):float3(1,.96,.49);
                float3 paint=lerp(body,rim,smoothstep(.4,.86,d));
                paint=lerp(paint,hot,1-smoothstep(.07,.28+edge*.22,d));
                return half4(paint*alpha,alpha)*.93;
            }
            float l=0;
            if(mode<.5){
                // Two independently rotating bands of sword seals and eight compass points.
                float u=repeatAngle(a+t*.047,16),v=repeatAngle(a-t*.032,8);
                float k=repeatAngle(a+t*.047,64);
                float mark=abs(r-.728)+.088*u;
                float diamond=abs(r-.87)+.28*v;
                l=.95*band(r-.899,.003,aa)+.54*band(r-.855,.002,aa);
                l+=band(diamond-.048,.004,aa)+.91*band(mark-.074,.003,aa);
                l+=band(u,.016,aa*7)*step(.53,r)*step(r,.78);
                l+=band(k,.11,aa*9)*step(.808,r)*step(r,.849);
                l+=.75*band(r-.608,.002,aa)+.53*band(r-.59,.004,aa);
                l+=.25*exp(-17*abs(r-.87))+.14*exp(-30*abs(r-.61));
                l+=.73*band(abs(r-.46)+v*.38-.27,.004,aa);
                l+=.22*exp(-5*r);
            }else if(mode<1.5){
                // Shield seen in projection, polar interference and hexagonal cells.
                float2 q=p*7/(1.4-.5*saturate(r));
                float2 grid=float2(1,1.73205);
                float2 b=(frac(q/grid+.5)-.5)*grid,c=frac(q/grid)*grid-grid*.5;
                float2 h=abs(dot(b,b)<dot(c,c)?b:c);
                float d=max(h.x,dot(h,float2(.5,.866025)));
                l=(.08+.18*band(d-.48,.01,.04)+.16*pow(saturate(r),4))*step(r,.89);
                l+=exp(-35*abs(r-.893))+.8*band(r-.89,.005,aa);
                l+=.19*exp(-28*abs(r-.88*frac(t*1.5)));
            }else if(mode<2.5){
                float h=abs(p.y)*(.68+.32*p.x);
                l=(1.24*exp(-64*h)+.56*exp(-9*h)+.08*exp(-3*h))*saturate(1-p.x*p.x);
            }else if(mode<3.5){
                float dist=abs(r-.79);
                l=exp(-24*dist)+.65*band(dist,.007,aa)+.44*band(r-.72,.002,aa);
                l+=exp(-8*r)*3;
            }else if(mode<5.5){
                float2 ray=abs(p);
                l=1.7*exp(-7*r)+exp(-58*min(ray.x,ray.y)-4*r);
                l+=.4*exp(-58*abs(ray.x-ray.y)-7*r);
            }else{
                float edge=abs(r-.81);
                l=.95*band(edge,.007,aa)+.47*exp(-edge*28)+.35*band(r-.72,.002,aa);
            }
            l*=1-smoothstep(.93,1,r);
            float intensity=l*_Phase.z;
            // Premultiplied dark enamel behind the light. Additive cyan alone vanishes against clouds.
            if(_Phase.w>.5){
                float3 ink=float3(.012,.042,.18),blue=float3(.025,.35,.95);
                float3 teal=float3(.025,.68,.73),gold=float3(1,.65,.19);
                float3 pigment=blue;
                float base=0;
                if(mode<.5){
                    float plate=1-smoothstep(.887,.91,r);
                    base=plate*(.19+.36*smoothstep(.27,.64,r)+.23*band(r-.86,.045,aa));
                    pigment=lerp(teal,gold,smoothstep(.51,.63,r));
                }else if(mode<1.5){
                    base=(1-smoothstep(.89,.91,r))*(.1+.57*smoothstep(.29,.9,r));
                    ink=float3(.003,.125,.165);
                    pigment=lerp(teal,gold,smoothstep(.832,.89,r));
                }else if(mode<2.5){
                    base=exp(-6*abs(p.y))*(1-p.x*p.x)*.74;
                    pigment=lerp(blue,teal,.41);
                }else base=.47*saturate(l);
                float fill=saturate(base*_Phase.z);
                float shine=saturate(intensity*.83);
                float3 light=lerp(pigment,float3(.85,1,1),smoothstep(1.14,2.7,intensity));
                return half4(ink*fill*(1-shine)+light*shine,fill+(1-fill)*shine);
            }
            half3 rgb=_Tint.rgb*intensity+max(0,intensity-.81)*.42;
            return half4(rgb,saturate(intensity*.78));
        }
        ENDCG
    }
 }
}
