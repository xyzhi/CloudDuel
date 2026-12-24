using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mistbound
{
    // Per encounter. The renderer consumes simulation events, never emits damage.
    public sealed class AirEffects : System.IDisposable
    {
        public static readonly Color Jade=new Color(.14f,.87f,1);
        // Reserve the pale jade for the guide and the distant afterglow.
        public static readonly Color Azure=new Color(.035f,.36f,.95f);
        public static readonly Color Amber=new Color(1,.31f,.055f);
        public static readonly Color Gold=new Color(1,.72f,.23f);
        readonly Camera camera;
        readonly Material light;
        readonly AirSparks sparks;
        readonly Mesh quad, sword;
        readonly Material metal;
        readonly MaterialPropertyBlock props=new MaterialPropertyBlock();
        readonly Matrix4x4[] batch=new Matrix4x4[128];
        readonly Matrix4x4 modelSpace;
        readonly List<Burst> bursts=new List<Burst>(48);
        static readonly int Phase=Shader.PropertyToID("_Phase"),Tint=Shader.PropertyToID("_Tint");
        struct Burst {public Vector3 position,normal; public float elapsed,radius;public Color color;}
        float time;
        public AirEffects(Camera view)
        {
            camera=view;
            var asset=Resources.Load<Shader>("Mistbound/SkyDuel/AirSigil");
            if(!asset)throw new System.InvalidOperationException("Missing AirSigil shader");
            light=new Material(asset);
            sparks=new AirSparks(view);
            quad=new Mesh{name="Sky duel light"};
            quad.vertices=new[]{new Vector3(-1,-1),new Vector3(1,-1),new Vector3(1,1),new Vector3(-1,1)};
            quad.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
            quad.triangles=new[]{0,1,2,0,2,3};
            var echo=Resources.Load<GameObject>("Mistbound/SkyDuel/EchoSword");
            if(echo){
                var filter=echo.GetComponentInChildren<MeshFilter>();
                sword=filter.sharedMesh;metal=filter.GetComponent<MeshRenderer>().sharedMaterial;
                modelSpace=echo.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
            }
        }

        public void Dispose()
        {
            sparks.Dispose();Object.Destroy(light);Object.Destroy(quad);
            bursts.Clear();
        }

        void Draw(int mode,Vector3 p,Quaternion q,float width,float height,Color color,float energy)
        {
            if(energy<=.001f||width<=0||height<=0)return;
            props.SetVector(Phase,new Vector4(mode,time,energy,color==Azure?1:0));props.SetColor(Tint,color);
            Graphics.DrawMesh(quad,Matrix4x4.TRS(p,q,new Vector3(width,height,1)),light,0,camera,0,props,ShadowCastingMode.Off,false);
        }

        public void Glow(Vector3 p,float radius,Color color,float power=1)
            =>Draw(5,p,camera.transform.rotation,radius,radius,color,power);

        public void Beam(Vector3 a,Vector3 b,float width,Color c,float power=1,bool swordTrail=false)
        {
            Vector3 d=b-a;
            if(d.sqrMagnitude<.00001f)return;
            var side=Vector3.Cross(camera.transform.forward,d);
            if(side.sqrMagnitude<.000001f)side=camera.transform.up;
            var normal=Vector3.Cross(d,side);
            if(normal.sqrMagnitude<1e-10f)return;
            Draw(swordTrail?7:2,(a+b)*.5f,Quaternion.LookRotation(normal,side),d.magnitude*.54f,width,c,power);
        }

        static Quaternion Plane(Vector3 forward)
            =>Quaternion.LookRotation(forward,Mathf.Abs(forward.y)>.98f?Vector3.forward:Vector3.up);

        public void Ring(Vector3 at,Vector3 normal,float size,Color color,float power)
            =>Draw(0,at,Plane(normal),size,size,color,power);

        // AirPrologue reversal, with the turn held until the player pushes.
        public void Reversal(Vector3 seal, Vector3 normal, float contact, float turn, float gain)
        {
            Ring(seal, normal, 2.68f, Azure, .95f * gain);
            Ring(seal - normal * .06f, normal, 1.41f, Gold, .52f * gain);
            if (contact < 0) return;
            float ripple = .45f + 2.85f * contact;
            Draw(3, seal, Plane(normal), ripple, ripple, Azure, .76f * (1-contact) * gain);
            Glow(seal, .92f, Gold, (.35f + turn * .52f) * gain);
        }

        public void Impact(Vector3 position,Vector3 normal,float radius,Color color)
        {
            if(normal.sqrMagnitude<1e-6f)normal=Vector3.up;
            if(bursts.Count==48)bursts.RemoveAt(0);
            sparks.Scatter(position,normal,color,Mathf.Clamp(radius*.57f,.6f,3.3f),radius>=6?88:25);
            bursts.Add(new Burst{position=position,normal=normal.normalized,radius=radius,color=color});
        }

        public void Wave(Vector3 center,float age,float speed,float duration,float gain)
        {
            var plane=Plane(Vector3.up);
            for(int i=0;i<2;i++){
                float t=age-i*duration*.1f;
                if(t<0||t>=duration)continue;
                float r=t*speed;
                Draw(6,center+Vector3.up*(i*.26f),plane,r,r,i==0?Jade:Gold,gain*(1-t/duration));
            }
        }

        void Blades(int count)
        {
            if(count==0||!sword||!metal)return;
            if(SystemInfo.supportsInstancing && metal.enableInstancing)
                Graphics.DrawMeshInstanced(sword,0,metal,batch,count,null,ShadowCastingMode.Off,false,0,camera,LightProbeUsage.Off);
            else for(int i=0;i<count;i++)
                Graphics.DrawMesh(sword,batch[i],metal,0,camera,0,null,ShadowCastingMode.Off,false);
        }

        int queued;

        public void Blade(Vector3 center,Quaternion rotation,float scale)
        {
            if(scale<=0)return;
            batch[queued++]=Matrix4x4.TRS(center,rotation,Vector3.one*scale)*modelSpace;
        }

        public void Scatter(Vector3 point,Vector3 normal,Color color,float scale,int count)
            =>sparks.Scatter(point,normal,color,scale,count);

        public void Stroke(Vector3 start,Vector3 end,float width,Color tint,float intensity)
            =>sparks.Stroke(start,end,width,tint,intensity);

        public void Ward(Vector3 center,Quaternion facing,float radius,Color tint,float power)
            =>Draw(1,center,facing,radius,radius,tint,power);

        public void Display(float dt)
        {
            time+=dt;
            Blades(queued);
            queued=0;
            for(int i=bursts.Count-1;i>=0;i--){
                var b=bursts[i];b.elapsed+=dt;
                float t=b.elapsed/.83f;
                if(t>=1){bursts.RemoveAt(i);continue;}
                bursts[i]=b;
                float gain=(1-t)*(1-t);
                float r=b.radius*(1-gain);
                var plane=Plane(b.normal);
                Draw(3,b.position,plane,r,r,b.color,gain);
                Glow(b.position,Mathf.Min(3,b.radius*.75f),b.color,gain);
                for(int j=0;j<9;j++){
                    float a=j*2.4f+b.position.y;
                    Vector3 d=plane*new Vector3(Mathf.Cos(a),Mathf.Sin(a),.34f*Mathf.Sin(7*a));
                    var end=b.position+d*(r*(.6f+.07f*j))-Vector3.up*t*t*.75f;
                    sparks.Stroke(end-d*(.49f*gain),end,.062f,b.color,gain);
                    if(b.radius<2.3f)continue;
                    // Branches run along the expanding rim, leaving space for the centre silhouette.
                    Vector3 last=end;
                    for(int n=1;n<=5;n++){
                        float arc=a+n*.071f;
                        float span=r*(.66f+.12f*Mathf.Sin(a*21+n*13+t*7));
                        var next=b.position+plane*new Vector3(span*Mathf.Cos(arc),span*Mathf.Sin(arc),r*.09f*Mathf.Sin(arc*5));
                        sparks.Stroke(last,next,.038f+.008f*r,b.color,gain*.78f);
                        last=next;
                    }
                }
                if(b.radius>=3){
                    float echo=Mathf.Max(0,t-.093f);
                    float radius=b.radius*echo*(2-echo)*1.14f;
                    Draw(3,b.position+b.normal*.16f,plane,radius,radius,Gold,.47f*gain);
                }
            }
            sparks.Flush(dt);
        }
    }
}
