Shader "Mistbound/Actor Paint"
{
    Properties { _Tint ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            half4 _Tint;
            float _CloudLevel;
            float4 _Acting;
            float4x4 _HeadSpace;
            struct Data {
                float4 pos : SV_POSITION;
                half3 color : COLOR;
                half3 normal : TEXCOORD0;
                float3 view : TEXCOORD1;
                UNITY_FOG_COORDS(2)
            };
            Data vert(appdata_full v) {
                UNITY_SETUP_INSTANCE_ID(v);
                Data o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color.rgb;
                if(_Acting.w>0){
                    float3 world=mul(unity_ObjectToWorld,v.vertex).xyz;
                    float3 face=mul(_HeadSpace,float4(world,1)).xyz;
                    float x=abs(face.x);
                    if(face.z>.071&&x<.071){
                        float lid=.0766+.0053*(x-.041)/.0265;
                        float shift=0;
                        if(x>.011&&abs(face.y-lid)<.014)
                            shift=(lid-face.y)*_Acting.x*.91;
                        if(x<.021&&abs(face.y-.022)<.006)
                            shift=(_Acting.y*(face.y-.022)*1.4+_Acting.z*x*.28);
                        o.pos=UnityWorldToClipPos(world+shift*_HeadSpace[1].xyz);
                    }
                }
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.view = WorldSpaceViewDir(v.vertex);
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }
            fixed4 frag(Data i) : SV_Target {
                half3 n = normalize(i.normal);
                half3 view = normalize(i.view);
                half d = dot(n,normalize(half3(-.46,.83,.42)));
                half rim = pow(1-saturate(dot(n,view)),3)*saturate(n.y+.56);
                half3 c = i.color * (.78 + .13*smoothstep(-.23,.09,d) + .13*d + .084*dot(n,view));
                c += half3(.16,.22,.21)*rim;
                #ifndef UNITY_COLORSPACE_GAMMA
                    c = GammaToLinearSpace(saturate(c));
                #endif
                half4 result = half4(c*_Tint.rgb,1);
                if(_CloudLevel>0){
                    float h=_WorldSpaceCameraPos.y-i.view.y;
                    float mist=1-smoothstep(_CloudLevel-7,_CloudLevel+9,h);
                    result.rgb=lerp(result.rgb,half3(.64,.79,.89),mist);
                }
                UNITY_APPLY_FOG(i.fogCoord,result);
                return result;
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
