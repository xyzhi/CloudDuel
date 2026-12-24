using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mistbound
{
    public enum FlightMode { Ground, Sword, Free }
    public enum AirArt { None, Slash, Array, Ward, Reversal }
    public enum AirEvent { Charge, Release, Cancel, Arrest, Return, Block, Hit, Fade, Land }

    // All coordinates are in arena space. Battle state and costs exist for this match only.
    public sealed class AirCombat
    {
        const float SlashRange=110f*.92f;
        public float SlashSpeed {get; internal set;}=110;
        public const float SealDistance=1.95f, BladeScale=.74f, TipLength=1.18f*BladeScale;
        internal const float HoldSeconds=.55f, CatchSeconds=.085f;
        public float LockRange {get; internal set;}=60;
        public struct Order
        {
            public FlightMode mode;
            public Vector3 movement;
            public Fighter target;
            public AirArt art;
            public bool offHand,interrupt,burst;
        }

        public sealed class Fighter
        {
            public readonly int team;
            public readonly FlightMode ceiling;
            public readonly bool sword;
            public Vector3 position, velocity, facing;
            // Local offsets survive movement and turns between two animation samples.
            internal Vector3? rightHandOffset, leftHandOffset;
            public Vector3 Focus => position + Vector3.up * 1.2f;
            public FlightMode Mode { get; internal set; }
            public float Life { get; internal set; } = 100;
            public float Energy { get; internal set; } = 100;
            public bool Alive => Life > 0;
            public float Shield { get; internal set; }
            public bool LosingLock => lost > 0;
            public AirArt Casting { get; internal set; }
            public Fighter Target { get; internal set; }
            public bool OffHand { get; internal set; }
            public float CastTime { get; internal set; }
            public int CastId { get; internal set; }
            internal float lost, recovery, stun, burstCooldown;
            public float BurstRemaining {get;internal set;}
            public float Windup=>Casting==AirArt.Slash?.2f:Casting==AirArt.Ward?.18f:Casting==AirArt.Reversal?.16f:.72f;
            internal float evadeTime,evadeCooldown;
            internal Vector3 evade;
            public AirTactic Tactic { get; internal set; }
            public bool Ready(AirArt art)=>Alive&&art>AirArt.None&&art<=AirArt.Reversal&&
                Casting==AirArt.None&&stun<=0&&recovery<=0&&cooldown[(int)art]<=0&&Energy>=Cost(art);
            internal readonly float[] cooldown = new float[5];
            internal Order input;
            internal FlightMode requested;
            internal Fighter bound;
            internal bool launched;
            public float BurstSpeed => Mode==FlightMode.Free?146:Mode==FlightMode.Sword?120:TopSpeed;
            public float TopSpeed => Mode==FlightMode.Free ? 68 : Mode==FlightMode.Sword ? 52 : 5;
            internal Fighter(int side, Vector3 point, Vector3 forward, FlightMode max, bool blade)
            {
                team=side;position=point;facing=forward;ceiling=max;sword=blade;
            }
        }

        public sealed class Shot
        {
            public int id, castId, ordinal;
            public AirArt art;
            public Fighter owner, target;
            public Vector3 position, direction;
            public bool Frozen => hold>0;
            internal Vector3 caughtAt,normal,radial;
            internal float Turn=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(.21f,.018f,hold));
            internal bool OnSeal=>art==AirArt.Array&&Frozen&&hold<=HoldSeconds-CatchSeconds;
            internal float hold, life, age, speed;
            internal Fighter reflector;
        }

        public readonly struct Cue
        {
            public readonly AirEvent kind;
            public readonly Fighter actor;
            public readonly AirArt art;
            public readonly Vector3 point, direction;
            public readonly int id;
            internal Cue(AirEvent e,Fighter a,AirArt skill,Vector3 p,Vector3 d,int serial)
            {kind=e;actor=a;art=skill;point=p;direction=d;id=serial;}
        }

        readonly List<Fighter> fighters=new List<Fighter>();
        readonly List<Shot> shots=new List<Shot>();
        readonly List<Cue> cues=new List<Cue>();
        public IReadOnlyList<Shot> Shots => shots;
        public IReadOnlyList<Fighter> Fighters => fighters;
        public IReadOnlyList<Cue> Events => cues;
        public float Radius { get; }
        public float Height { get; }
        // Return true when a segment crosses solid scenery. No scene dependency in the solver.
        public Func<Vector3,Vector3,bool> Obstructed;
        int serial;

        public AirCombat(float radius=80,float height=60)
        {
            if(radius<=1||height<=1)throw new ArgumentOutOfRangeException();
            Radius=radius;Height=height;
        }

        public Fighter Join(int team,Vector3 position,Vector3 forward,FlightMode ceiling,bool hasSword=true)
        {
            var f=new Fighter(team,Clamp(position),Horizontal(forward,Vector3.forward),ceiling,hasSword);
            if(f.position.y>0){
                if(ceiling==FlightMode.Ground||(!hasSword && ceiling==FlightMode.Sword))
                    throw new ArgumentException("This fighter must spawn on the ground");
                f.Mode=ceiling;
            }
            f.requested=f.Mode;
            f.input.mode=f.Mode;
            fighters.Add(f);
            return f;
        }

        Vector3 Clamp(Vector3 p)
        {
            var ground=Vector3.ClampMagnitude(new Vector3(p.x,0,p.z),Radius);
            ground.y=Mathf.Clamp(p.y,0,Height);
            return ground;
        }

        static Vector3 Horizontal(Vector3 v,Vector3 fallback)
        {
            v.y=0;
            return v.sqrMagnitude<.0001f?fallback:v.normalized;
        }

        bool Enemy(Fighter f,Fighter t)=>t!=null && t.team!=f.team && t.Alive && fighters.Contains(t);
        bool Blocked(Vector3 a,Vector3 b)=>Obstructed!=null && Obstructed(a,b);
        bool Clear(Fighter f,Fighter t)=>Enemy(f,t) && (t.Focus-f.Focus).sqrMagnitude<=LockRange*LockRange && !Blocked(f.Focus,t.Focus);

        public Fighter Acquire(Fighter f)
        {
            if(Enemy(f,f.Target)&&(Clear(f,f.Target)||f.lost<.25f))return f.Target;
            Fighter best=null;
            float score=float.MaxValue;
            foreach(var other in fighters){
                if(!Clear(f,other))continue;
                var v=other.Focus-f.Focus;
                float cosine=Vector3.Dot(f.facing,v.normalized);
                if(cosine<-.35f)continue;
                float s=v.magnitude+12*(1-cosine);
                if(s<score){best=other;score=s;}
            }
            return best;
        }

        // Input adapters submit the same order before Step. A cast is a one-shot request.
        public bool Submit(Fighter f,Order order)
        {
            if(!fighters.Contains(f)||!f.Alive||order.mode<FlightMode.Ground||order.mode>f.ceiling||
                (order.mode==FlightMode.Sword&&!f.sword)||order.art<AirArt.None||order.art>AirArt.Reversal)return false;
            order.movement=Vector3.ClampMagnitude(order.movement,1);
            if(!Enemy(f,order.target))order.target=null;
            f.input=order;
            return true;
        }

        // The caller supplies camera forward and input axes so remapping stays outside the simulation.
        public Order PlayerOrder(Fighter f,Vector3 forward,Vector2 move,float climb,FlightMode mode,
            AirArt art=AirArt.None,bool offHand=false)
        {
            var ahead=Horizontal(forward,f.facing);
            var direction=ahead*move.y+Vector3.Cross(Vector3.up,ahead)*move.x;
            if(mode!=FlightMode.Ground)direction+=Vector3.up*climb;
            return new Order{mode=mode,movement=direction,target=Acquire(f),art=art,offHand=offHand};
        }

        public Order Pursue(Fighter f,FlightMode mode,float range=12)
            =>AirTactics.Decide(this,f,mode,range);

        public void Step(float seconds)
        {
            cues.Clear();
            Integrate(seconds);
        }

        internal void BeginFrame()=>cues.Clear();
        internal void Integrate(float seconds)
        {
            // Subdivide long render frames. Events survive all substeps of the caller's frame.
            if(!(seconds>0)||float.IsInfinity(seconds))return;
            int steps=Mathf.CeilToInt(seconds*120);
            float dt=seconds/steps;
            for(int step=0;step<steps;step++){
                foreach(var f in fighters)if(f.Alive)Advance(f,dt);
                for(int i=shots.Count-1;i>=0;i--)if(!Fly(shots[i],dt))shots.RemoveAt(i);
            }
        }

        static float Cost(AirArt a)=>a==AirArt.Array?24:a==AirArt.Reversal?20:a==AirArt.Ward?12:5;
        static bool Offensive(AirArt a)=>a==AirArt.Slash||a==AirArt.Array;
        void Signal(AirEvent kind,Fighter f)=>cues.Add(new Cue(kind,f,f.Casting,f.Focus,f.facing,f.CastId));
        void Stop(Fighter f)
        {
            if(f.Casting!=AirArt.None&&!f.launched)Signal(AirEvent.Cancel,f);
            f.Casting=AirArt.None;f.bound=null;f.CastTime=0;f.launched=false;
        }

        void Advance(Fighter f,float dt)
        {
            for(int i=1;i<5;i++)f.cooldown[i]=Mathf.Max(0,f.cooldown[i]-dt);
            f.stun=Mathf.Max(0,f.stun-dt);
            f.Shield=Mathf.Max(0,f.Shield-dt);
            f.recovery=Mathf.Max(0,f.recovery-dt);
            var input=f.input;
            f.evadeTime=Mathf.Max(0,f.evadeTime-dt);
            f.evadeCooldown=Mathf.Max(0,f.evadeCooldown-dt);
            if(input.interrupt&&!f.launched)Stop(f);
            f.input.interrupt=false;
            f.input.art=AirArt.None;
            f.requested=input.mode;
            if(f.requested!=FlightMode.Ground)f.Mode=f.requested;
            if(input.target!=f.Target){f.Target=input.target;f.lost=0;}
            if(f.Target!=null){
                f.lost=Clear(f,f.Target)?0:f.lost+dt;
                if(!Enemy(f,f.Target)||f.lost>.25f){f.Target=null;f.input.target=null;f.lost=0;}
            }
            bool landing=f.requested==FlightMode.Ground&&f.Mode!=FlightMode.Ground;
            if(landing)Stop(f);
            if(!landing&&f.Ready(input.art)&&(!Offensive(input.art)||Clear(f,f.Target))){
                f.Casting=input.art;f.CastId=++serial;f.bound=f.Target;f.OffHand=input.offHand;Signal(AirEvent.Charge,f);
            }
            f.input.burst=false;
            f.burstCooldown=Mathf.Max(0,f.burstCooldown-dt);
            f.BurstRemaining=Mathf.Max(0,f.BurstRemaining-dt);
            if(landing||f.Mode==FlightMode.Ground||f.Casting==AirArt.Array||f.stun>0)f.BurstRemaining=0;
            else if(input.burst&&f.burstCooldown<=0&&input.movement.sqrMagnitude>.01f){
                f.BurstRemaining=.23f;f.burstCooldown=1.2f;
            }
            var desired=input.movement*(f.BurstRemaining>0?f.BurstSpeed:f.TopSpeed);
            if(f.Casting==AirArt.Array||f.stun>0)desired=Vector3.zero;
            if(f.Mode==FlightMode.Ground)desired.y=0;
            else if(landing)desired.y=-9;
            else if(f.position.y<1.25f)desired.y=Mathf.Max(desired.y,(1.25f-f.position.y)*6);
            f.velocity=Vector3.MoveTowards(f.velocity,desired,dt*(f.Mode==FlightMode.Ground?40:f.BurstRemaining>0?780:f.Mode==FlightMode.Sword?240:350));
            var next=Clamp(f.position+f.velocity*dt);
            if(!landing&&f.Mode!=FlightMode.Ground)next.y=Mathf.Max(next.y,Mathf.Min(f.position.y,1.1f));
            if(Blocked(f.Focus,next+Vector3.up*1.2f))next=f.position;
            f.velocity=(next-f.position)/dt;f.position=next;
            if(landing&&next.y<=.001f){f.Mode=FlightMode.Ground;Signal(AirEvent.Land,f);}
            var dir=Horizontal(f.velocity,f.facing);
            if(f.Target!=null){
                var aim=Horizontal(f.Target.Focus-f.Focus,f.facing);
                dir=f.Mode==FlightMode.Free?Vector3.RotateTowards(aim,dir,.72f,0):aim;
            }
            f.facing=Vector3.RotateTowards(f.facing,dir,dt*(f.Mode==FlightMode.Sword?8:12),0).normalized;
            if(f.Casting==AirArt.None)return;
            f.CastTime+=dt;
            if(!f.launched){
                if(Offensive(f.Casting)&&f.bound!=f.Target){Stop(f);return;}
                if(f.CastTime>=f.Windup){
                    if(Offensive(f.Casting)&&(!Clear(f,f.bound)||Vector3.Dot(f.facing,Horizontal(f.bound.Focus-f.Focus,f.facing))<.08f)){
                        if(f.CastTime>f.Windup+.19f)Stop(f);
                        return;
                    }
                    Launch(f);
                }
            }
            if(f.CastTime>=f.Windup+.28f)Stop(f);
        }

        void Launch(Fighter f)
        {
            f.launched=true;
            var art=f.Casting;
            f.Energy-=Cost(art);
            f.cooldown[(int)art]=art==AirArt.Slash?.8f:3;
            f.recovery=.32f;
            var offset=f.OffHand?f.leftHandOffset:f.rightHandOffset;
            var hand=offset.HasValue?f.position+Quaternion.LookRotation(f.facing)*offset.Value:f.Focus+f.facing*.52f;
            cues.Add(new Cue(AirEvent.Release,f,art,hand,f.facing,f.CastId));
            if(!Offensive(art)){
                f.Shield=art==AirArt.Ward?3.4f:2;
                if(art==AirArt.Reversal)foreach(var s in shots){
                    if(s.target!=f||s.Frozen||(s.position-f.Focus).sqrMagnitude>18*18)continue;
                    s.hold=HoldSeconds;s.reflector=f;
                    if(s.art==AirArt.Array){
                        // Keep the incoming blade order on the two concentric bands of the seal.
                        s.caughtAt=s.position;
                        var toward=s.owner.Focus-f.Focus;
                        s.normal=toward.sqrMagnitude>.0001f?toward.normalized:-s.direction;
                        var side=Vector3.Cross(Vector3.up,-s.normal);
                        side=side.sqrMagnitude>.0001f?side.normalized:Vector3.right;
                        float angle=s.ordinal*Mathf.PI/8;
                        s.radial=side*Mathf.Cos(angle)+Vector3.Cross(-s.normal,side)*Mathf.Sin(angle);
                    }else cues.Add(new Cue(AirEvent.Arrest,f,art,s.position,s.direction,s.id));
                }
                return;
            }
            int count=art==AirArt.Array?16:1;
            var delta=f.bound.Focus-hand;
            // Sword waves commit to the aim at release. Only array blades can turn in flight.
            if(count==1)delta+=Vector3.ClampMagnitude(f.bound.velocity*Mathf.Min(.55f,delta.magnitude/SlashSpeed),5);
            var axis=delta.sqrMagnitude>.0001f?delta.normalized:f.facing;
            var right=Vector3.Cross(Vector3.up,axis);
            right=right.sqrMagnitude<.001f?Vector3.right:right.normalized;
            var up=Vector3.Cross(axis,right);
            for(int i=0;i<count;i++){
                float a=i*Mathf.PI*2/count;
                var radial=right*Mathf.Cos(a)+up*Mathf.Sin(a);
                var origin=hand;
                if(count>1)origin=f.Focus+radial*(i%2==0?3.55f:2.35f)+axis*(i%2==0?0:1);
                var shot=new Shot{id=++serial,castId=f.CastId,ordinal=i,art=art,owner=f,target=f.bound,
                    position=origin,direction=(axis+radial*(count>1?.14f:0)).normalized,
                    speed=count==1?SlashSpeed:72+i%2*1.6f,life=count==1?SlashRange/SlashSpeed:2.2f};
                shots.Add(shot);
            }
        }

        bool Fly(Shot s,float dt)
        {
            if(s.Frozen){
                bool seated=s.OnSeal;
                s.hold=Mathf.Max(0,s.hold-dt);
                if(s.art==AirArt.Array){
                    float approach=Mathf.Clamp01((HoldSeconds-s.hold)/CatchSeconds);
                    var contact=s.reflector.Focus+s.normal*SealDistance+s.radial*(s.ordinal%2==0?1.62f:.84f);
                    s.position=Vector3.Lerp(s.caughtAt,contact+s.normal*TipLength,approach);
                    // Pivot outwards so the tips meet the seal before turning back towards the caster.
                    float turn=s.Turn*Mathf.PI;
                    var fan=Vector3.Cross(s.normal,s.radial)*.8f+s.radial*.6f;
                    s.direction=fan*Mathf.Sin(turn)-s.normal*Mathf.Cos(turn);
                    if(!seated&&s.OnSeal)
                        cues.Add(new Cue(AirEvent.Arrest,s.reflector,AirArt.Reversal,contact,s.direction,s.id));
                }
                if(!s.Frozen){
                    s.target=s.owner;s.owner=s.reflector;s.reflector=null;
                    s.direction=s.art==AirArt.Array?s.normal:-s.direction;
                    s.speed=118;s.age=1;
                    cues.Add(new Cue(AirEvent.Return,s.owner,s.art,s.position,s.direction,s.id));
                }
                return true;
            }
            s.age+=dt;s.life-=dt;
            var t=s.target;
            if(t!=null&&!Enemy(s.owner,t))s.target=t=null;
            if(t!=null&&s.art==AirArt.Array&&s.age>.041f)s.direction=Vector3.RotateTowards(s.direction,(t.Focus-s.position).normalized,dt*15,0);
            var travel=s.direction*s.speed*dt;
            var end=s.position+travel;
            if(s.life<=0||Blocked(s.position,end)){
                cues.Add(new Cue(AirEvent.Fade,s.owner,s.art,s.position,s.direction,s.id));return false;
            }
            if(t!=null){
                var closest=s.position+s.direction*Mathf.Clamp(Vector3.Dot(t.Focus-s.position,s.direction),0,travel.magnitude);
                bool ward=t.Shield>0;
                if((closest-t.Focus).sqrMagnitude<=(ward?4.84f:.81f)){
                    if(!ward){
                        t.Life=Mathf.Max(0,t.Life-(s.art==AirArt.Array?4:15));t.stun=.24f;
                        Stop(t);
                    }
                    cues.Add(new Cue(ward?AirEvent.Block:AirEvent.Hit,t,s.art,closest,s.direction,s.id));
                    return false;
                }
            }
            s.position=end;return true;
        }
    }
}
