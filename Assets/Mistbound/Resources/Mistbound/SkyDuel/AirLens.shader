Shader "Mistbound/Air Lens" {
 Properties { _MainTex ("Camera",2D)="white"{} }
 SubShader {
 Cull Off ZWrite Off ZTest Always
 CGINCLUDE
 #include "UnityCG.cginc"
 sampler2D _MainTex,_Soft;
 float4 _MainTex_TexelSize,_Shot;
 UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
 half4 soften(v2f_img i):SV_Target{
    float2 d=_MainTex_TexelSize.xy*1.35;
    half4 c=tex2D(_MainTex,i.uv)*.28;
    c+=.18*(tex2D(_MainTex,i.uv+d)+tex2D(_MainTex,i.uv-d));
    d.x=-d.x;
    return c+.18*(tex2D(_MainTex,i.uv+d)+tex2D(_MainTex,i.uv-d));
 }
 half4 grade(v2f_img i):SV_Target{
    float2 uv=i.uv,p=uv-.5;
    float r=length(p);
    float speed=saturate(_Shot.y)*smoothstep(.26,.66,r);
    float2 depthUV=i.uv;
    #if UNITY_UV_STARTS_AT_TOP
      if(_MainTex_TexelSize.y<0)depthUV.y=1-depthUV.y;
    #endif
    float depth=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,depthUV));
    float2 q=uv-p*speed*.003*sin(r*55-_Time.y*32);
    half3 c=tex2D(_MainTex,q).rgb;
    half3 b=tex2D(_Soft,uv).rgb;
    float farBlur=smoothstep(_Shot.x*1.25+1,_Shot.x*2.5+4,depth)*(1-smoothstep(4,11,_Shot.x));
    c=lerp(c,b,.48*farBlur);
    c=lerp(c,.5*(tex2D(_MainTex,q-p*.019).rgb+tex2D(_MainTex,q-p*.042).rgb),speed*.32);
    float haze=smoothstep(16,112,depth)*_Shot.w*(1-step(_ProjectionParams.z*.99,depth));
    // Transparent sword light inherits the depth of the distant clouds behind it.
    float chroma=max(c.r,max(c.g,c.b))-min(c.r,min(c.g,c.b));
    haze*=1-.56*smoothstep(.25,.58,chroma);
    c=lerp(c,float3(.68,.83,.93),.56*haze);
    float high=smoothstep(.72,1,max(b.r,max(b.g,b.b)));
    c+=.145*b*high*(1-c*.57);
    c=(c-.45)*1.045+.45;
    c+=float3(.019,.006,-.012)*smoothstep(.48,1,c.r);
    float angle=atan2(p.y,p.x+.00001);
    float streak=pow(saturate(sin(angle*87+sin(angle*23)*4)),10);
    c+=speed*streak*.14*saturate(sin(r*21-_Time.y*43+angle*31)+.4);
    float luma=dot(c,float3(.24,.68,.08));
    half3 ink=lerp(float3(.07,.075,.13),float3(1,.86,.52),smoothstep(.42,.57,luma));
    c=lerp(c,ink+.24*streak*smoothstep(.1,.56,r),_Shot.z*.58);
    return half4(c*(1-.21*dot(p,p)),1);
 }
 ENDCG
 Pass {
 CGPROGRAM
 #pragma vertex vert_img
 #pragma fragment soften
 ENDCG
 }
 Pass {
 CGPROGRAM
 #pragma target 3.0
 #pragma vertex vert_img
 #pragma fragment grade
 ENDCG
 }
 }
}
