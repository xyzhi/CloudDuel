Shader "Mistbound/Court Silk"
{
    Properties {
        _Tint ("Tint", Color) = (1,1,1,1)
        [NoScaleOffset] _Pigment ("Face and brocade", 2D) = "white" {}
        [NoScaleOffset] _Detail ("Normal XY / AO / Gold", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            half4 _Tint,_SpellLight;
            float4 _Acting;
            sampler2D _Pigment, _Detail;
            struct Data {
                float4 pos : SV_POSITION;
                half3 color : COLOR;
                half3 normal : TEXCOORD0;
                float3 view : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 tangent : TEXCOORD4;
                UNITY_FOG_COORDS(3)
            };
            Data vert(appdata_full v) {
                Data o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color.rgb;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.uv = v.texcoord.xy;
                o.tangent = half4(UnityObjectToWorldDir(v.tangent.xyz), v.tangent.w * unity_WorldTransformParams.w);
                o.view = WorldSpaceViewDir(v.vertex);
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }
            half4 frag(Data i, float facing : VFACE) : SV_Target {
                float3 n=normalize(i.normal);
                float3 view=normalize(i.view);
                // The globe carries its own coordinates. Lid coverage comes from
                // the head surface in front, so looking aside never moves the lashes.
                if(i.uv.x < -4){
                    float2 q=(i.uv+float2(6,0))*float2(4.38,4.02);
                    float r=length(q);
                    float aa=clamp(fwidth(r),.03,.42);
                    float3 ink=float3(.105,.064,.11);
                    float3 iris=lerp(i.color*1.48,i.color*.39,smoothstep(-.84,.5,q.y));
                    iris=lerp(ink,iris,smoothstep(.39-aa,.39+aa,r)*(1-smoothstep(.85-aa,.92+aa,r)));
                    float3 c=lerp(iris,float3(1,.952,.91),smoothstep(1-aa,1+aa,r));
                    c+=.88*(1-smoothstep(.11,.21+aa*.35,length(q-float2(-.31,.31))));
                    c+=.29*(1-smoothstep(.04,.15,length(q-float2(.32,-.4))));
                    #ifndef UNITY_COLORSPACE_GAMMA
                        c=GammaToLinearSpace(saturate(c));
                    #endif
                    half4 eyeColor=half4(c*_Tint.rgb+_SpellLight.rgb*.32,1);
                    UNITY_APPLY_FOG(i.fogCoord,eyeColor);
                    return eyeColor;
                }
                float3 key=normalize(float3(.52,.79,.57));
                float3 pigment=i.color;
                // The gold and teal threads are painted in separate palette ranges.
                float metal=smoothstep(.22,.35,pigment.g-pigment.b)*smoothstep(.53,.83,pigment.r);
                // Unmapped pieces use negative U and keep their authored vertex color.
                if (i.uv.x >= 0) {
                    bool socket=i.uv.x>1.5;
                    bool warrior=i.uv.x>3.5;
                    if(socket)i.uv.x-=warrior?4:2;
                    float4 detail=tex2D(_Detail,i.uv);
                    float2 xy=detail.rg*2-1;
                    float3 t=normalize(i.tangent.xyz);
                    float3 b=cross(n,t)*i.tangent.w;
                    n=normalize(n*sqrt(saturate(1-dot(xy,xy)))+t*xy.x+b*xy.y);
                    float2 painted=i.uv;
                    if(_Acting.w>0 && i.uv.y>.58){
                        float2 pixel=float2(abs(frac(i.uv.x*2)*1024-512),(1-i.uv.y)*2048);
                        float eye=1-smoothstep(115,172,abs(pixel.x-196));
                        float close=eye*(1-smoothstep(51,82,abs(pixel.y-448)))*_Acting.x;
                        if(!socket)painted.y-=clamp((pixel.y-455)*close*6,-80,78)/2048;
                        float lip=(1-smoothstep(66,103,pixel.x))*(1-smoothstep(22,43,abs(pixel.y-695)));
                        painted.y+=lip*(_Acting.y*(pixel.y-695)*.53-_Acting.z*pixel.x*.081)/2048;
                    }
                    pigment=tex2D(_Pigment,painted).rgb*detail.b;
                    if(socket && i.uv.y>.58){
                        float2 p=float2(abs(frac(i.uv.x*2)*1024-512),(1-i.uv.y)*2048);
                        float x=(p.x-193)/111;
                        float y=p.y-448+(warrior?16:12)*x;
                        float open=1-saturate(_Acting.x);
                        float arch=saturate(1-x*x);
                        float upper=22*arch-(warrior?49:61)*arch*open;
                        float lower=22*arch+(warrior?3:10)*arch*open;
                        clip(max(upper-y,y-lower));
                        // Replace only the painted eye; keep the brows and cheek tint.
                        float mask=smoothstep(364,382,p.y)*(1-smoothstep(493,515,p.y))
                            *smoothstep(45,68,p.x)*(1-smoothstep(364,382,p.x));
                        float3 skin=tex2D(_Pigment,float2(i.uv.x,1-520./2048)).rgb;
                        pigment=lerp(pigment,skin,mask);
                        float aa=clamp(fwidth(y),1,10);
                        float lash=upper-7-19*max(0,x-1);
                        float width=(7+5*saturate(x+.3))*(1-smoothstep(1,1.39,x))*(warrior?.77:1);
                        float lashInk=(1-smoothstep(width-aa,width+aa,abs(y-lash)))
                            *smoothstep(-1.09,-.91,x)*(1-smoothstep(1.25,1.39,x));
                        float rim=(1-smoothstep(1,4+aa,abs(y-lower)))*arch*open;
                        pigment=lerp(pigment,float3(.34,.13,.15),rim*.64);
                        pigment=lerp(pigment,float3(.115,.055,.095),lashInk);
                    }
                    metal=detail.a;
                }
                if (facing<0) { n=-n; pigment*=.7; }
                float silk=smoothstep(.095,.25,max(pigment.b,pigment.g)-pigment.r)
                          +smoothstep(.27,.54,pigment.r-pigment.g);
                float d=dot(n,key),nv=saturate(dot(n,view));
                float h=saturate(dot(n,normalize(key+view)));
                float3 ambient=lerp(float3(.56,.55,.67),float3(1.03,.98,.94),smoothstep(-.59,.79,d));
                if(i.uv.y>.58 && i.uv.x>=0)
                    ambient=lerp(ambient,float3(.99,.955,.94),.47);
                float3 c=pigment*(ambient+.059*nv);
                c+=metal*(float3(1,.86,.54)*(.082+.48*pow(h,26))+.15*pow(1-nv,2));
                float edge=pow(1-nv,3.2);
                c+=float3(.28,.5,.56)*edge*smoothstep(-.2,.45,n.y-n.x*.38)*.59;
                c+=silk*float3(.16,.17,.22)*pow(h,16)*.56;
                c+=float3(.26,.184,.116)*pow(saturate(dot(n,normalize(float3(-.69,.51,-.48)))),4)*(.46+edge);
                #ifndef UNITY_COLORSPACE_GAMMA
                    c=GammaToLinearSpace(saturate(c));
                #endif
                c+=_SpellLight.rgb*(.32+.68*edge+.36*max(0,n.y));
                half4 result=half4(c*_Tint.rgb,1);
                UNITY_APPLY_FOG(i.fogCoord,result);
                return result;
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
