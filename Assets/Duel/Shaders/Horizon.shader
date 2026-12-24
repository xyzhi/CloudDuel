Shader "Cloud Duel/Veil"
{
    Properties { [PerRendererData] _MainTex ("Texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct V {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR;};
            V vert(appdata_full v)
            {
                V o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                o.color=v.color;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float2 uv=i.uv;
                float side=pow(abs(uv.x*2-1),3);
                float top=smoothstep(.78,1,uv.y)*(.55+.31*side);
                float bottom=1-smoothstep(-.04,.207,uv.y);
                float h=.98*bottom+top+.14*side;
                float3 tint=lerp(float3(.014,.058,.1),float3(.038,.11,.17),uv.y);
                return half4(tint,saturate(h)*i.color.a);
            }
            ENDCG
        }
    }
}
