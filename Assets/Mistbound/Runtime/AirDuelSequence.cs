using UnityEngine;
using F = Mistbound.AirCombat.Fighter;

namespace Mistbound
{
    // Authored movement feeds the same acceleration limits, lock checks and projectiles as live play.
    // Waypoints are in arena space. No Transform is teleported and no impact is pre-awarded.
    public sealed class AirDuelSequence
    {
        readonly struct Key
        {
            public readonly float time;
            public readonly Vector3 p;
            public Key(float t,float x,float y,float z){time=t;p=new Vector3(x,y,z);}
        }
        static readonly Key[] chase={
            new Key(0,-42,13,14),new Key(.7f,-24,15,14),new Key(1.43f,13,20,14),
            new Key(2,39,23,6),new Key(2.8f,30,29,-26),new Key(3.65f,-9,20,-32),
            new Key(4.32f,11,19,-12),new Key(4.78f,19,18,-10),new Key(5.65f,19,18,-10),
            new Key(6.45f,35,26,9),new Key(7.18f,32,22,19),new Key(7.56f,32,22,19),new Key(8.42f,30,22,19),
            new Key(9.26f,-12,19,27),new Key(10,-46,25,-5),new Key(10.66f,-25,27,-33),
            new Key(11.5f,19,16,-36),new Key(12.28f,42,22,-9),new Key(13,27,25,21),
            new Key(14,-17,16,24),new Key(14.6f,-36,14,17),new Key(16.16f,-36,14,17),
            new Key(16.56f,-31,17,-3),new Key(17,-8,21,-35),new Key(18,28,25,-15),
            new Key(18.45f,27,19,1),new Key(19.3f,22,18,4),new Key(20,11,15,26),
            new Key(20.7f,-20,19,19),
            new Key(21.16f,-20,19,19),new Key(21.47f,-21,12,19),
            new Key(22.4f,-43,20,-16),new Key(23.45f,-15,24,-28),new Key(24.7f,-20,14,0)};
        static readonly Key[] pursuit={
            new Key(0,-58,15,10),new Key(.7f,-46,14,11),new Key(1.43f,-11,17,14),
            new Key(2,21,24,10),new Key(2.8f,44,26,-12),new Key(3.65f,9,27,-36),
            new Key(4.32f,-18,22,-24),new Key(4.75f,-16,18,-10),new Key(5.25f,-16,18,-10),
            new Key(5.56f,-16,24,-9),new Key(6.45f,5,28,0),new Key(7.34f,-34,17,18),
            new Key(8.8f,-34,17,18),new Key(9.34f,-12,20,31),new Key(10,-41,25,17),
            new Key(10.66f,-42,29,-17),new Key(11.5f,-6,23,-34),new Key(12.28f,36,19,-31),
            new Key(13,42,27,6),new Key(14,36,21,29),new Key(14.65f,34,19,16),
            new Key(15.67f,34,19,16),new Key(16.52f,-16,20,11),new Key(17,-31,14,-25),
            new Key(18,10,20,-32),new Key(18.48f,-3,19,-13),
            new Key(19.05f,-3,19,-13),new Key(19.29f,-5.4f,20,-8.6f),
            new Key(19.59f,-5.4f,20,-8.6f),new Key(20,24,26,8),new Key(20.64f,9,16,20),
            new Key(21.4f,9,16,20),new Key(22.4f,36,24,6),new Key(23.45f,32,18,-25),
            new Key(24.7f,20,14,0)};
        static Vector3 Path(Key[] keys,float time)
        {
            int i=0;
            while(i+1<keys.Length&&keys[i+1].time<=time)i++;
            if(i+1==keys.Length)return keys[i].p;
            var a=keys[i];var b=keys[i+1];
            var prev=keys[Mathf.Max(i-1,0)];var next=keys[Mathf.Min(i+2,keys.Length-1)];
            float span=b.time-a.time,u=Mathf.Clamp01((time-a.time)/span);
            // A held pose needs zero tangents at both ends, including the adjoining curves.
            // Drifting during a hold makes the shooter's lead miss a stationary guard.
            if(a.p==b.p)return a.p;
            var va=prev.p==a.p&&i>0?Vector3.zero:(b.p-prev.p)*(span/(b.time-prev.time));
            var vb=i+2==keys.Length||b.p==next.p?Vector3.zero:(next.p-a.p)*(span/(next.time-a.time));
            return Vector3.Lerp(a.p,b.p,u*u*(3-2*u))+u*(1-u)*((1-u)*va-u*vb);
        }

        public readonly F visitor,master;
        readonly AirCombat match;
        float previous=-1;
        public AirDuelSequence(AirCombat match)
        {
            this.match=match;
            match.LockRange=84;
            match.SlashSpeed=80;
            visitor=match.Join(1,chase[0].p,Vector3.right,FlightMode.Sword);
            master=match.Join(0,pursuit[0].p,Vector3.right,FlightMode.Free,false);
        }

        bool Cross(float t,float key)=>previous<key&&t>=key;
        void Command(F f,F enemy,Key[] route,float t,bool lockOn,AirArt art,bool left)
        {
            const float lead=.085f;
            bool burst=Cross(t,.92f)||Cross(t,10.8f)||Cross(t,16.44f);
            match.Submit(f,new AirCombat.Order{
                mode=f.ceiling,target=lockOn?enemy:null,burst=burst,
                movement=(Path(route,t+lead)-f.position)/(lead*(f.BurstRemaining>0||burst?f.BurstSpeed:f.TopSpeed)),art=art,offHand=left});
        }

        void Direct(float t)
        {
            var visitorArt=Cross(t,5.06f)||Cross(t,7.45f)||Cross(t,18.62f)?AirArt.Slash:
                Cross(t,14.6f)||Cross(t,27.85f)?AirArt.Ward:Cross(t,26.5f)?AirArt.Array:AirArt.None;
            var masterArt=Cross(t,7.21f)?AirArt.Ward:Cross(t,14.76f)||Cross(t,20.78f)?AirArt.Slash:
                Cross(t,27.48f)?AirArt.Reversal:AirArt.None;
            bool aim=t>=4.4f&&t<5.76f||t>=6.96f&&t<8.87f||t>=14.17f&&t<16.26f||
                t>=18.14f&&t<19.59f||t>=20.45f&&t<21.75f||t>=24.1f;
            Command(visitor,master,chase,t,aim,visitorArt,t>=7&&t<10);
            Command(master,visitor,pursuit,t,aim,masterArt,t>=14&&t<16.6f);
            previous=t;
        }

        // Do not quantize a fast projectile or a counter to the recorder frame interval.
        int tick;
        public float AdvanceTo(float time)
        {
            const float dt=1f/120;
            int start=tick,end=Mathf.FloorToInt(time*120+.0001f);
            match.BeginFrame();
            while(tick<end){
                Direct(tick*dt);
                match.Integrate(dt);
                tick++;
            }
            return (tick-start)*dt;
        }
    }
}
