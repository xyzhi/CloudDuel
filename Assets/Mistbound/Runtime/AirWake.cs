using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mistbound
{
    // One dynamic strip per emitter. UV.y is age in seconds normalized to the lifetime.
    public sealed class AirWake : System.IDisposable
    {
        const int Capacity=72;
        struct Knot {public Vector3 point,edge;public float stamp,power;}
        readonly Knot[] history=new Knot[Capacity];
        readonly List<Vector3> vertices=new List<Vector3>(Capacity*2);
        readonly List<Vector2> uv=new List<Vector2>(Capacity*2);
        readonly List<Color> colors=new List<Color>(Capacity*2);
        readonly List<int> indices=new List<int>(Capacity*6);
        readonly Mesh mesh=new Mesh{name="Sword wake"};
        readonly Material material;
        readonly Camera lens;
        readonly float lifetime;
        readonly bool robe;
        int count;
        float clock;
        public AirWake(Camera camera,float seconds,bool robe=false)
        {
            lens=camera;lifetime=seconds;this.robe=robe;
            material=new Material(Resources.Load<Shader>("Mistbound/SkyDuel/AirSilk"));
            material.SetFloat("_Robe",robe?1:0);
            mesh.MarkDynamic();
        }

        public void Sample(Vector3 point,Vector3 edge,Color tint,float power,float dt,Transform tail)
        {
            clock+=dt;
            while(count>0&&clock-history[count-1].stamp>lifetime)count--;
            if(count>0&&(point-history[0].point).sqrMagnitude>400)count=0;
            if(dt>0&&power>.01f){
                if(count==0||clock-history[0].stamp>=.011f||(point-history[0].point).sqrMagnitude>.21f){
                    count=Mathf.Min(count+1,Capacity);
                    System.Array.Copy(history,0,history,1,count-1);
                    history[0]=new Knot{point=point,edge=edge,stamp=clock,power=power};
                }
            }
            if(count<2&&!tail)return;
            vertices.Clear();uv.Clear();colors.Clear();indices.Clear();
            var last=history[0].edge;
            for(int i=0;i<count;i++){
                var k=history[i];
                float u=Mathf.Clamp01((clock-k.stamp)/lifetime);
                var tangent=history[Mathf.Max(i-1,0)].point-history[Mathf.Min(i+1,count-1)].point;
                var side=Vector3.Cross(lens.transform.position-k.point,tangent).normalized;
                if(Vector3.Dot(side,last)<0)side=-side;
                if(Vector3.Dot(k.edge,last)<0)k.edge=-k.edge;
                var cameraSide=side;
                side=Vector3.Lerp(k.edge,side,.32f+.65f*Mathf.Min(1,u*4)).normalized;
                if(side.sqrMagnitude<.001f)side=last;
                last=side;
                float span=(.25f+.55f*u)*(.52f+.66f*k.power);
                if(robe){
                    // Flare from the hem into two shoulders of mist. Keep a profile in banked side views.
                    float open=1-Mathf.Exp(-u*13);
                    span=(.47f+.91f*open+.54f*u)*(.63f+.37f*k.power);
                    side=Vector3.Lerp(side,cameraSide,.45f).normalized;
                }
                var width=side*span;
                vertices.Add(k.point-width);vertices.Add(k.point+width);
                uv.Add(new Vector2(-1,u));uv.Add(new Vector2(1,u));
                tint.a=k.power;colors.Add(tint);colors.Add(tint);
                if(i==0)continue;
                int j=i*2;
                indices.Add(j-2);indices.Add(j);indices.Add(j+1);
                indices.Add(j-2);indices.Add(j+1);indices.Add(j-1);
            }
            if(tail){
                Tassel(tail,power,1);
                Tassel(tail,power,-1);
            }
            mesh.Clear(false);
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetColors(colors);mesh.SetTriangles(indices,0);
            material.SetFloat("_Clock",clock);
            Graphics.DrawMesh(mesh,Matrix4x4.identity,material,0,lens,0,null,ShadowCastingMode.Off,false);
        }

        // Two short woven cords, attached to the actual pommel even during sword recall.
        void Tassel(Transform tail,float speed,int sign)
        {
            float scale=tail.lossyScale.x;
            var p=tail.position;
            var back=-tail.forward;
            float length=(sign>0?.9f:.69f)*scale;
            for(int i=0;i<=12;i++){
                float t=i/12f;
                float phase=clock*(6+speed*8)-t*6+sign;
                var dir=(back*(.14f+speed)+Vector3.down*(1.03f-speed*.93f+.14f*Mathf.Sin(phase))
                    +tail.right*(sign*(.12f+.25f*t)+.24f*Mathf.Cos(phase))).normalized;
                if(i>0)p+=dir*(length/12);
                var across=Vector3.Cross(lens.transform.position-p,dir).normalized;
                var width=across*(scale*(.014f-.009f*t+.005f*Mathf.Sin(t*3)));
                int j=vertices.Count;
                vertices.Add(p-width);vertices.Add(p+width);
                uv.Add(new Vector2(-1,t+2));uv.Add(new Vector2(1,t+2));
                var dye=i<2?new Color(1,.62f,.15f):new Color(.86f,.069f,.094f);
                colors.Add(dye);colors.Add(dye);
                if(i==0)continue;
                indices.Add(j-2);indices.Add(j);indices.Add(j+1);
                indices.Add(j-2);indices.Add(j+1);indices.Add(j-1);
            }
        }

        public void Dispose(){Object.Destroy(mesh);Object.Destroy(material);}
    }
}
