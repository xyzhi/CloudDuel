Shader "Mistbound/Air Silk" {
 SubShader {
  Tags {"Queue"="Transparent+22" "RenderType"="Transparent"}
  Blend One OneMinusSrcAlpha Cull Off ZWrite Off
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   float _Clock,_Robe;
   struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half4 tint:COLOR;};
   V vert(appdata_full i){V o;o.pos=UnityObjectToClipPos(i.vertex);o.uv=i.texcoord.xy;o.tint=i.color;return o;}
   half4 frag(V i):SV_Target{
    float x=i.uv.x,u=i.uv.y,t=_Clock;
    if(u>1.5)return half4(i.tint.rgb*(.76+.24*saturate(1-abs(x+.34))),1);
    if(_Robe>.5){
      float bend=x+.095*u*sin(13*u-5*t);
      float a=abs(bend);
      float v=sin(12*u-4*t+sign(x)*1.4);
      float lane=.52+.10*v+.075*sin(21*u-5*t);
      float wave=abs(a-lane);
      float aa=min(.07,.64*fwidth(x));
      float core=exp(-wave*10)*.33+.61*exp(-wave/(.029+aa));
      float edge=abs(a-.75-.08*v);
      float gold=exp(-edge/(.014+aa))*(.92+.25*sin(32*u-8*t));
      float mist=.53*exp(-3*a*a)*(.79+.21*sin(24*x+11*u-4*t));
      float wisp=exp(-abs(a-.27-.15*v)/(.026+aa))*.42;
      float fade=i.tint.a*pow(saturate(1-u),1.32)*(1-smoothstep(.81,1,a));
      half3 rgb=half3(.008,.19,.32)*mist+half3(.025,.57,.73)*core+half3(.31,.72,1)*wisp+half3(1,.63,.16)*gold;
      return half4(rgb*fade,saturate((mist+core+wisp+gold)*fade*.97));
    }
    float a=x+.11*u*sin(u*13-t*7)+.06*u*sin(u*22+t*12);
    float fog=exp(-6*a*a)*(.24+.055*sin(a*22+u*14-t*5));
    float silk=0;
    [unroll]for(int j=0;j<5;j++){
      float lane=(j-2)*.21*(1-.6*u)+.12*sin(u*(6+j)+j*5-t*4)*u;
      float d=abs(a-lane);
      float w=.018+.027*(1-u)+min(.055,fwidth(a)*.45);
      silk+=exp(-d/w)*(.41+.18*sin(25*u+j*7-t*9));
    }
    float2 grid=float2(x*4,u*13-t*1.65);
    float2 cell=frac(grid)-.5;
    float seed=frac(sin(dot(floor(grid),float2(12.95,48.19)))*138.91);
    float mote=exp(-length(cell*float2(23,6)))*step(.76,seed)*2;
    float k=(fog+silk+mote)*i.tint.a*pow(saturate(1-u),1.6)*(1-smoothstep(.72,1,abs(x)));
    half3 color=lerp(i.tint.rgb,half3(.89,.98,1),saturate(.43+silk*.6));
    return half4(color*k,saturate(k*.74));
   }
   ENDCG
  }
 }
}
