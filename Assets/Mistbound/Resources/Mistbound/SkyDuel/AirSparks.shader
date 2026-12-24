Shader "Mistbound/Air Sparks" {
 SubShader {
  Tags {"Queue"="Transparent+35" "RenderType"="Transparent"}
  Blend One OneMinusSrcAlpha Cull Off ZWrite Off
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct V { float4 pos:SV_POSITION;half4 color:COLOR;float2 uv:TEXCOORD0; };
   V vert(appdata_full v){
    V o;o.pos=UnityObjectToClipPos(v.vertex);o.color=v.color;o.uv=v.texcoord.xy;return o;
   }
   half4 frag(V i):SV_Target{
    float x=abs(i.uv.x);
    if(i.uv.y>1.5){
      float y=2*i.uv.y-5;
      float edge=length(float2(x*(1+.28*y),y));
      float opacity=.94*(1-smoothstep(.74,.99,edge));
      return half4(i.color.rgb*opacity*(.83+.17*x),opacity);
    }
    float hot=exp(-x*6);
    float intensity=(hot+.24*exp(-2.4*x))*i.color.a*smoothstep(0,.22,i.uv.y);
    return half4(lerp(i.color.rgb,half3(1,.99,.93),hot*.63)*intensity,saturate(.68*intensity));
   }
   ENDCG
  }
 }
}
