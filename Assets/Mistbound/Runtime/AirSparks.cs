using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mistbound
{
    // Dynamic streaks, fragments and arcing sword edges share a single submission per stage.
    internal sealed class AirSparks : System.IDisposable
    {
        const int MaxParticles=640,MaxQuads=1152;
        struct Spark
        {
            public Vector3 start,speed;
            public Color tint;
            public float age,life,width,drag;
        }
        readonly Spark[] pool=new Spark[MaxParticles];
        readonly List<Vector3> positions=new List<Vector3>(4*MaxQuads);
        readonly List<Vector2> uv=new List<Vector2>(4*MaxQuads);
        readonly List<Color> colors=new List<Color>(4*MaxQuads);
        readonly List<int> indices=new List<int>(6*MaxQuads);
        readonly Material material;
        readonly Camera lens;
        readonly Mesh mesh=new Mesh{name="Sword sparks"};
        int active;
        float seed;
        public int Count=>active;
        public AirSparks(Camera view)
        {
            lens=view;
            material=new Material(Resources.Load<Shader>("Mistbound/SkyDuel/AirSparks"));
            mesh.MarkDynamic();
        }
        public void Scatter(Vector3 p,Vector3 normal,Color tint,float scale,int count,float push=0)
        {
            var basis=Quaternion.FromToRotation(Vector3.forward,normal);
            seed+=.674f;
            for(int j=0;j<count&&active<MaxParticles;j++){
                float a=seed+j*2.39996f;
                float u=Mathf.Repeat(.31415f*j+seed,1);
                var direction=basis*new Vector3(Mathf.Sin(a),Mathf.Cos(a),push+.57f*Mathf.Sin(a*5));
                pool[active++]=new Spark{start=p,speed=direction*(scale*(3+10*u)),
                    tint=Color.Lerp(tint,Color.white,u*.67f),life=.23f+.52f*Mathf.Repeat(j*.713f+seed,1),
                    width=scale*(.014f+.043f*(1-u)),drag=2.7f+u};
            }
        }
        public void Stroke(Vector3 a,Vector3 b,float width,Color color,float intensity)
        {
            int k=positions.Count;
            if(k>=4*MaxQuads||intensity<.004f)return;
            var side=Vector3.Cross(b-a,lens.transform.position-a);
            if(side.sqrMagnitude<1e-9f)return;
            side=side.normalized*width;
            positions.Add(a-side);positions.Add(a+side);positions.Add(b+side);positions.Add(b-side);
            uv.Add(new Vector2(-1,0));uv.Add(new Vector2(1,0));uv.Add(new Vector2(1,1));uv.Add(new Vector2(-1,1));
            color.a=intensity;
            for(int n=0;n<4;n++)colors.Add(color);
            indices.Add(k);indices.Add(k+1);indices.Add(k+2);indices.Add(k);indices.Add(k+2);indices.Add(k+3);
        }
        public void Flush(float dt)
        {
            for(int j=active-1;j>=0;j--){
                var s=pool[j];
                s.age+=dt;
                if(s.age>=s.life){pool[j]=pool[--active];continue;}
                pool[j]=s;
                float t=s.age,gain=1-t/s.life;
                float damp=Mathf.Exp(-t*s.drag);
                var p=s.start+s.speed*((1-damp)/s.drag)+Vector3.down*(3.6f*t*t);
                var d=s.speed*damp+Vector3.down*(7.2f*t);
                Stroke(p-d*.031f,p+d*.003f,s.width*(.5f+gain),s.tint,gain*gain*1.48f);
            }
            if(positions.Count==0)return;
            mesh.Clear();
            mesh.SetVertices(positions);mesh.SetUVs(0,uv);mesh.SetColors(colors);mesh.SetTriangles(indices,0);
            Graphics.DrawMesh(mesh,Matrix4x4.identity,material,0,lens,0,null,ShadowCastingMode.Off,false);
            positions.Clear();indices.Clear();colors.Clear();uv.Clear();
        }
        public void Dispose(){Object.Destroy(mesh);Object.Destroy(material);}
    }
}
