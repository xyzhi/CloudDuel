using UnityEngine;
using F = Mistbound.AirCombat.Fighter;
using Order = Mistbound.AirCombat.Order;

namespace Mistbound
{
    public enum AirTactic { Search, Chase, Probe, Circle, Retreat, Evade, Guard, Counter, Charge }

    // Only the autonomous driver uses this policy. Decisions issue ordinary combat orders.
    static class AirTactics
    {
        static bool Open(AirCombat m,F f,Vector3 direction,float distance)
        {
            var p=f.position+direction*distance;
            return p.y>=0&&p.y<=m.Height&&p.x*p.x+p.z*p.z<m.Radius*m.Radius&&
                (m.Obstructed==null||!m.Obstructed(f.Focus,p+Vector3.up*1.2f));
        }

        static Vector3 Side(Vector3 normal)
        {
            var v=Vector3.Cross(Vector3.up,normal);
            return v.sqrMagnitude>.001f?v.normalized:Vector3.right;
        }

        static Vector3 Steer(AirCombat m,F f,Vector3 move,FlightMode mode)
        {
            if(mode==FlightMode.Ground)move.y=0;
            if(move.sqrMagnitude<.001f||Open(m,f,move.normalized,3))return move;
            var side=Side(move);
            if(Open(m,f,side,3))return side;
            if(Open(m,f,-side,3))return -side;
            if(mode!=FlightMode.Ground&&Open(m,f,Vector3.up,3))return Vector3.up;
            return Vector3.zero;
        }

        public static Order Decide(AirCombat m,F f,FlightMode mode,float range)
        {
            if(mode>f.ceiling||(mode==FlightMode.Sword&&!f.sword))mode=f.Mode;
            var target=m.Acquire(f);
            var order=new Order{target=target,mode=mode};
            if(!f.Alive)return order;
            if(f.evadeTime>0){
                f.Tactic=AirTactic.Evade;
                order.movement=Steer(m,f,f.evade,mode);
                return order;
            }

            float soon=float.PositiveInfinity;
            Vector3 incoming=Vector3.zero;
            int volley=0;
            foreach(var shot in m.Shots){
                if(shot.target!=f||shot.Frozen)continue;
                Vector3 delta=f.Focus-shot.position;
                var relative=shot.direction*shot.speed-f.velocity;
                float eta=Vector3.Dot(delta,relative)/Mathf.Max(.01f,relative.sqrMagnitude);
                if(shot.art==AirArt.Array){
                    volley++;
                    eta=delta.magnitude/shot.speed;
                }else if((delta-relative*eta).sqrMagnitude>2.56f)continue;
                if(eta<=0||eta>=soon)continue;
                soon=eta;incoming=shot.direction;
            }
            bool charging=target!=null&&target.Target==f&&target.Casting==AirArt.Slash&&!target.launched;
            if(charging&&target.CastTime>.045f&&Vector3.Distance(target.Focus,f.Focus)<33&&soon>.4f){
                soon=.4f;incoming=(f.Focus-target.Focus).normalized;
            }
            if(f.Shield<=0&&f.Casting!=AirArt.Ward&&f.Casting!=AirArt.Reversal){
                if(soon>.18f&&soon<.34f&&volley>=3&&f.Ready(AirArt.Reversal)){
                    f.Tactic=AirTactic.Counter;
                    order.art=AirArt.Reversal;
                    return order;
                }
                if(soon>.20f&&soon<.35f&&f.Ready(AirArt.Ward)){
                    f.Tactic=AirTactic.Guard;
                    order.art=AirArt.Ward;
                    return order;
                }
                if(soon<.52f&&f.evadeCooldown<=0&&f.stun<=0){
                    var side=Side(incoming);
                    if(!Open(m,f,side,4))side=-side;
                    var dodge=Steer(m,f,side,mode);
                    if(dodge.sqrMagnitude>.01f){
                        f.evade=dodge;f.evadeTime=f.Mode==FlightMode.Ground?.55f:.19f;f.evadeCooldown=1.45f;
                        f.Tactic=AirTactic.Evade;order.interrupt=true;order.movement=dodge;
                        return order;
                    }
                }
            }

            if(target==null){
                f.Tactic=AirTactic.Search;
                order.movement=Steer(m,f,Side(f.facing)*.18f,mode);
                // Approach a visible opponent outside the lock cone/range without casting.
                float nearest=float.PositiveInfinity;
                foreach(var other in m.Fighters){
                    if(other.team==f.team||!other.Alive)continue;
                    var to=other.Focus-f.Focus;
                    if(to.sqrMagnitude>=nearest||m.Obstructed!=null&&m.Obstructed(f.Focus,other.Focus))continue;
                    nearest=to.sqrMagnitude;
                    order.movement=Steer(m,f,to.normalized,mode);
                    f.Tactic=AirTactic.Chase;
                }
                return order;
            }
            Vector3 gap=target.position-f.position;
            float distance=gap.magnitude;
            var axis=distance>.01f?gap/distance:f.facing;
            range=Mathf.Max(4,range);
            f.Tactic=distance>range+4?AirTactic.Chase:distance<range-3?AirTactic.Retreat:AirTactic.Circle;
            var move=axis*Mathf.Clamp((distance-range)/(mode==FlightMode.Ground?5:16),-1,1)+Side(axis)*(mode==FlightMode.Ground?.32f:.08f);
            if(mode!=FlightMode.Ground)move.y=Mathf.Clamp(gap.y*.2f,-1,1);
            order.movement=Steer(m,f,move,mode);
            order.burst=distance>48&&Vector3.Dot(order.movement,axis)>.85f;
            if(f.Casting!=AirArt.None){
                f.Tactic=f.Casting==AirArt.Ward?AirTactic.Guard:
                    f.Casting==AirArt.Reversal?AirTactic.Counter:AirTactic.Charge;
            }else if(!f.LosingLock&&target.Shield<.5f&&distance<=32){
                if(distance>=8&&distance<=23&&target.velocity.magnitude<6&&f.Ready(AirArt.Array)){
                    f.Tactic=AirTactic.Charge;order.art=AirArt.Array;
                }else if(f.Ready(AirArt.Slash)){
                    f.Tactic=AirTactic.Probe;order.art=AirArt.Slash;order.offHand=(f.CastId&1)!=0;
                }
            }
            return order;
        }
    }
}
