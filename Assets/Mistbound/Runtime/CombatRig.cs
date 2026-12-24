using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mistbound
{
    public enum AirPose { Ground, Sword, Hover, Dive }

    // Procedural animation layer. Root movement belongs to the caller.
    // After Animator sampling, before ActorMotion publishes its contact callback.
    [DefaultExecutionOrder(-10),DisallowMultipleComponent]
    public sealed class CombatRig : MonoBehaviour
    {
        public AirPose pose;
        // Forward speed divided by the current movement mode's top speed.
        [Range(0,1)] public float flightSpeed;
        public float bow;
        internal bool backScabbard;
        public float ForwardTilt { get; private set; }
        public float Brake { get; private set; }
        float speed, trailingSpeed;
        [Range(-1,1)] public float bank,lean;
        [Range(0,1)] public float aimWeight,guardWeight;
        [Range(0,1)] public float sealPhase,palmTurn;
        public Transform gaze,leftAim,rightAim,leftFoot,rightFoot,leftElbow,rightElbow,leftKnee,rightKnee;
        public Transform leftPalm,rightPalm;
        [SerializeField] Transform[] joints;
        public Vector3 RobeHem=>bones["Hips"].TransformPoint(0,-.31f,0);
        public int JointCount => joints.Length;
        static readonly string[] Shapes={"TwistL","TwistR","RaiseL","RaiseR","Push","Fold","Dive","Seal"};
        static readonly string[] Fingers={"Thumb","Index","Middle","Ring","Little"};
        readonly Dictionary<string,Transform> bones=new Dictionary<string,Transform>(88);
        Animator animator;
        ActorMotion motion;
        SkinnedMeshRenderer[] skins;
        int[,] indices;
        Quaternion[] sampled;
        Quaternion headBind;
        Vector3 baseHip;
        bool applied;
        Limb[] limbs;

#if UNITY_EDITOR
        public void Bind()
        {
            joints=transform.Find("Rig/Hips").GetComponentsInChildren<Transform>(true);
            var scarf=transform.Find("Rig/Hips/Spine/Chest/Scarf0/Scarf1/Scarf2");
            if(joints.Length!=(scarf?88:85))throw new InvalidOperationException("Expected 85 combat joints plus optional scarf chain");
            Transform Palm(string side){
                var t=new GameObject(side+"Palm").transform;
                t.SetParent(Array.Find(joints,j=>j.name==side+"Hand"),false);
                var grip=Array.Find(joints,j=>j.name==side+"Grip");
                var axis=(grip.position-t.parent.position).normalized;
                t.position=grip.position+axis*.055f;
                t.rotation=Quaternion.LookRotation(axis,transform.forward);
                return t;
            }
            leftPalm=Palm("Left");
            rightPalm=Palm("Right");
        }
#endif
        sealed class Limb
        {
            public Transform arm,fore,hand,grip,thigh,shin,foot;
            public Quaternion upper,lower,leg,knee,ankle,sole;
            public float sign;
            public Dictionary<string,Transform> parts=new Dictionary<string,Transform>();
            public Transform[] fingers=new Transform[15];
            public Limb(CombatRig owner,string prefix){
                foreach(var entry in owner.bones)
                    if(entry.Key.StartsWith(prefix,StringComparison.Ordinal))parts[entry.Key.Substring(prefix.Length)]=entry.Value;
                arm=parts["Arm"];fore=parts["Forearm"];hand=parts["Hand"];grip=parts["Grip"];
                thigh=parts["Thigh"];shin=parts["Shin"];foot=parts["Foot"];
                upper=arm.localRotation;lower=fore.localRotation;leg=thigh.localRotation;
                knee=shin.localRotation;ankle=foot.localRotation;
                sole=Quaternion.Inverse(owner.transform.rotation)*foot.rotation;
                sign=Mathf.Sign(owner.transform.InverseTransformPoint(arm.position).x);
                for(int i=0;i<15;i++)fingers[i]=parts[Fingers[i/3]+i%3];
            }
        }

        void Awake()
        {
            animator=GetComponent<Animator>();motion=GetComponent<ActorMotion>();
            sampled=new Quaternion[joints.Length];
            foreach(var t in joints)bones.Add(t.name,t);
            headBind=Quaternion.Inverse(transform.rotation)*bones["Head"].rotation;
            limbs=new[]{new Limb(this,"Left"),new Limb(this,"Right")};
            skins=GetComponentsInChildren<SkinnedMeshRenderer>();
            indices=new int[skins.Length,Shapes.Length];
            for(int j=0;j<skins.Length;j++){
                Mesh mesh=skins[j].sharedMesh;
                for(int k=0;k<Shapes.Length;k++){
                    indices[j,k]=-1;
                    for(int m=0;m<mesh.blendShapeCount;m++)
                        if(mesh.GetBlendShapeName(m).EndsWith(Shapes[k],StringComparison.Ordinal))indices[j,k]=m;
                }
            }
        }
        void Offset(Transform t,float pitch,float yaw=0,float roll=0)
        {
            var root=transform.rotation;
            t.rotation=root*Quaternion.Euler(pitch,yaw,roll)*Quaternion.Inverse(root)*t.rotation;
        }
        void Shape(int id,float weight)
        {
            for(int j=0;j<skins.Length;j++){
                int i=indices[j,id];
                if(i>=0)skins[j].SetBlendShapeWeight(i,100*Mathf.Clamp01(weight));
            }
        }
        // Restore before Animator writes next pose. Additional bones otherwise drift during pause.
        void Update()=>Restore();
        void Restore()
        {
            if(!applied)return;
            for(int i=0;i<joints.Length;i++)joints[i].localRotation=sampled[i];
            bones["Hips"].localPosition=baseHip;
            applied=false;
        }
        void OnDisable()
        {
            Restore();
            ResetFlight();
            if(skins!=null)for(int i=0;i<Shapes.Length;i++)Shape(i,0);
        }
        public void ResetFlight()
        {
            speed=trailingSpeed=ForwardTilt=Brake=0;
        }

        // The chest leads the legs. The gap on sudden deceleration produces a short
        // counter-lean without depending on a one-frame velocity derivative.
        void UpdateFlight(bool ride,bool dive)
        {
            float requested=Mathf.Clamp01(flightSpeed);
            float dt=Time.deltaTime;
            speed=Mathf.Lerp(speed,requested,1-Mathf.Exp(-dt*14));
            trailingSpeed=Mathf.Lerp(trailingSpeed,requested,1-Mathf.Exp(-dt*5));
            float deceleration=Mathf.InverseLerp(.075f,.31f,trailingSpeed-speed);
            Brake=Mathf.SmoothStep(0,1,deceleration)*(1-speed);
            float forward=ride?35*speed:dive?54+26*speed:3+77*Mathf.Pow(speed,1.4f);
            ForwardTilt=Mathf.Clamp(forward+lean*12,ride?0:-12,ride?35:85);
            ForwardTilt=Mathf.Lerp(ForwardTilt,ride?0:-23,Brake);
        }
        static float Pulse(float t,float a,float b,float c,float d)=>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t))*Mathf.SmoothStep(1,0,Mathf.InverseLerp(c,d,t));

        void LateUpdate()
        {
            for(int i=0;i<joints.Length;i++)sampled[i]=joints[i].localRotation;
            var hips=bones["Hips"];
            baseHip=hips.localPosition;applied=true;
            if(motion.Current==ActorAction.Death){
                ResetFlight();
                for(int i=0;i<Shapes.Length;i++)Shape(i,0);
                return;
            }
            float t=(animator.IsInTransition(0)?animator.GetNextAnimatorStateInfo(0):animator.GetCurrentAnimatorStateInfo(0)).normalizedTime;
            float cast=motion.Current==ActorAction.Cast?Pulse(t,.17f,.55f,.72f,1):0;
            float strike=motion.Current==ActorAction.Attack?Pulse(t,.24f,.44f,.53f,.94f):0;
            float wave=Mathf.Sin(t*2*Mathf.PI);
            bool air=pose!=AirPose.Ground,ride=pose==AirPose.Sword,dive=pose==AirPose.Dive;
            if(air)UpdateFlight(ride,dive);
            else ResetFlight();
            float tilt=ForwardTilt,roll=air?bank*23:0;
            float stream=ride?0:Mathf.InverseLerp(15,80,tilt);
            float stretch=ride?0:Mathf.Max(trailingSpeed,dive?.56f*(1-Brake):0);
            bool hit=motion.Current==ActorAction.Hit;
            float guard=hit?0:guardWeight;
            float aim=hit?0:Mathf.Max(aimWeight,cast)*(1-guard);
            var target=gaze?gaze:rightAim?rightAim:leftAim;
            Vector3 dir=target?transform.InverseTransformDirection(target.position-bones["Chest"].position):Vector3.forward;
            float yaw=Mathf.Clamp(Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg,-80,80)*aim;
            float pitch=Mathf.Clamp(-Mathf.Atan2(dir.y,new Vector2(dir.x,dir.z).magnitude)*Mathf.Rad2Deg,-52,55)*aim;
            // Keep the flight line stable when the pilot looks across a shoulder.
            var look=Quaternion.Euler(Mathf.Clamp(pitch+6,-18,46),Mathf.Clamp(yaw,-60,60),roll*.45f);
            float aimYaw=yaw;
            yaw*=1-.62f*stream;
            pitch*=1-.65f*stream;
            if(air)hips.position+=transform.up*((ride?-.034f-.031f*Mathf.Abs(bank)-.047f*speed-.055f*Brake:.02f*wave)*transform.lossyScale.y);
            Offset(hips,tilt*(.47f+.31f*stream),yaw*.19f,roll*.69f);
            Offset(bones["Spine"],tilt*(.32f-.19f*stream)+pitch*.21f+8*bow,yaw*.3f,roll*.21f);
            Offset(bones["Lumbar"],tilt*.08f,yaw*.12f);
            Offset(bones["Chest"],tilt*(.21f-.12f*stream)+pitch*.32f,yaw*.35f,roll*.1f);
            Offset(bones["Thorax"],pitch*.08f,yaw*.05f);
            Offset(bones["Neck"],-tilt*.4f+pitch*.26f,yaw*.09f,-roll*.28f);
            Offset(bones["Head"],-tilt*.33f+pitch*.21f+9*bow,yaw*.07f,-roll*.2f);
            var head=bones["Head"];
            head.rotation=Quaternion.Slerp(head.rotation,transform.rotation*look*headBind,stream);
            float lag=air?7+(ride?21:36)*Mathf.Max(stretch,trailingSpeed)-17*Brake:motion.Current==ActorAction.Run?12:0;
            // Let the long locks and ribbon fan out behind a rigid shoulder scabbard.
            float clearance=backScabbard?Mathf.Clamp(27-lag*.74f,0,26):0;
            Offset(bones["Ribbon"],lag*.65f+27*stream+clearance,-aimYaw*.5f*stream,3*wave);
            if(bones.TryGetValue("Scarf0",out var scarf)){
                // Follow the chest at rest. In flight, let the cloth stream behind
                // the actor even when the upper body turns sideways to cast.
                float wind=air?Mathf.Max(trailingSpeed,stretch):motion.Current==ActorAction.Run?.4f:0;
                var tip=bones["Scarf2"];
                Offset(scarf,2*wave,-bank*4);
                Offset(bones["Scarf1"],4*Mathf.Sin(t*2*Mathf.PI-.8f)+5*Brake,-bank*5,3*wave);
                if(wind>0){
                    var trail=transform.TransformDirection(.38f-bank*.16f,.09f+.28f*stream+.06f*wave,-1);
                    var turn=Quaternion.FromToRotation(tip.position-scarf.position,trail);
                    scarf.rotation=Quaternion.Slerp(Quaternion.identity,turn,wind*.88f)*scarf.rotation;
                }
                Offset(tip,(5+5*wind)*Mathf.Sin(t*2*Mathf.PI-1.6f)+8*Brake,-bank*6);
            }
            Offset(bones["Beard0"],-6-tilt*.12f-4*cast+guard*6+stretch*34,0,-roll*.3f);
            Offset(bones["Beard1"],-3+2*wave+stretch*29);
            Offset(bones["Beard2"],2*wave+stretch*21,0,2*wave);

            for(int i=0;i<2;i++){
                var l=limbs[i];var parts=l.parts;
                bool left=i==0;
                float s=l.sign;
                if(air){
                    l.thigh.localRotation=l.leg;l.shin.localRotation=l.knee;l.foot.localRotation=l.ankle;
                    if(ride){
                        var pad=left?leftFoot:rightFoot;
                        var ankle=pad?pad.position:transform.TransformPoint(new Vector3(s*.085f,.093f,-s*.131f));
                        var hint=left?leftKnee:rightKnee;
                        Solve(l.thigh,l.shin,l.foot,ankle,hint?hint.position-l.thigh.position:transform.forward+s*transform.right*.21f,1);
                        l.foot.rotation=(pad?pad.rotation:transform.rotation)*l.sole;
                    }else{
                        float sweep=Mathf.Lerp(-14,15,stretch)-34*Brake;
                        Offset(l.thigh,sweep+(s*13+wave*4)*(1-.75f*stretch),0,s*(6-4*stretch));
                        Offset(l.shin,Mathf.Lerp(27-8*s+4*wave,7,stretch)+11*Brake);
                        Offset(l.foot,26+wave*5-12*stretch-32*Brake);
                    }
                    if(motion.Current<=ActorAction.Run){
                        l.arm.localRotation=l.upper;l.fore.localRotation=l.lower;
                        float sweep=ride?16+20*speed:10+27*Mathf.Sin(stream*Mathf.PI);
                        float spread=ride?37-18*speed:23-16*stream;
                        Offset(l.arm,sweep-40*Brake,0,s*(spread+20*Brake)+wave*3);
                        Offset(l.fore,-18-6*wave+9*stream);
                    }
                }
                var aimAt=left?leftAim:rightAim;
                float reach=aimAt?aim:0;
                float sealWeight=guard;
                if (!aimAt && (left ? rightAim : leftAim)) sealWeight=Mathf.Max(guard,cast*aim);
                if(reach>0&&guard<=0){
                    Vector3 direction=(aimAt.position-l.arm.position).normalized;
                    Vector3 forward=Quaternion.AngleAxis(aimYaw,transform.up)*transform.forward;
                    direction=Vector3.RotateTowards(forward,direction,1.35f,0);
                    if(palmTurn>0)direction=(direction+transform.up*(.24f*Mathf.Sin(palmTurn*Mathf.PI))).normalized;
                    var hint=left?leftElbow:rightElbow;
                    Vector3 bend=hint?hint.position-l.arm.position:transform.right*s*.52f-transform.up;
                    float length=(l.arm.position-l.fore.position).magnitude+(l.fore.position-l.hand.position).magnitude;
                    Solve(l.arm,l.fore,l.hand,l.arm.position+direction*length*.94f,bend,reach);
                    l.hand.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(l.grip.position-l.hand.position,direction),reach)*l.hand.rotation;
                    if(palmTurn>0)l.hand.rotation=Quaternion.AngleAxis(128*palmTurn,direction)*l.hand.rotation;
                }else if(sealWeight>0){
                    var chest=bones["Chest"];
                    var basis=transform.rotation*Quaternion.Euler(tilt,yaw,roll);
                    var lateral=basis*Vector3.right*s;
                    var up=basis*Vector3.up;
                    var forward=basis*Vector3.forward;
                    float fold=Mathf.Sin(sealPhase*Mathf.PI);
                    var offset=guard>0 ? lateral*(.145f-.078f*fold)+forward*(.32f-.036f*fold)
                        +up*(.09f*fold-.03f+s*.04f*Mathf.Cos(sealPhase*Mathf.PI)) : lateral*.19f+forward*.28f-up*.086f;
                    var goal=chest.position+offset*transform.lossyScale.y;
                    Solve(l.arm,l.fore,l.hand,goal,lateral*1.5f-up,sealWeight);
                    var seal=Quaternion.FromToRotation(l.grip.position-l.hand.position,up*.92f-lateral*(guard>0?1:.3f));
                    l.hand.rotation=Quaternion.Slerp(Quaternion.identity,seal,sealWeight)*l.hand.rotation;
                    l.hand.rotation=Quaternion.AngleAxis(s*guard*(42-85*sealPhase),forward)*l.hand.rotation;
                }
                float lift=Mathf.Clamp01(Vector3.Dot((l.fore.position-l.arm.position).normalized,transform.up)+.97f);
                Offset(parts["Clavicle"],-lift*8,0,s*lift*12);
                Offset(parts["UpperTwist"],lift*12,yaw*.08f);
                Offset(parts["LowerTwist"],0,s*(reach*20+strike*11));
                Offset(parts["Cuff"],4*wave-lift*12,s*sealWeight*29,s*sealWeight*32);
                Offset(parts["Fringe"],3*wave-lift*8,0,s*sealWeight*14);
                Offset(parts["Hair0"],lag*.32f+31*stream+clearance*.82f,-aimYaw*.55f*stream,s*1.5f*wave);
                Offset(parts["Hair1"],lag*.47f+wave*2);
                Offset(parts["Hair2"],lag*.36f+wave*3);
                Offset(parts["Sash"],lag*.65f+wave*4,0,s*3);
                float clothLag=lag*(1-.84f*stream);
                Offset(parts["FrontPanel"],ride?7:-4-lift*2,0,s*(air?5:1));
                Offset(parts["BackPanel"],clothLag*.52f+2*wave,0,s*(air?6:1));
                Offset(parts["FrontHem"],clothLag*.18f+2*wave);
                Offset(parts["BackHem"],clothLag*.49f+4*wave);
                Offset(parts["Toe"],air&&!ride?8:0);
                for(int j=0;j<15;j++){
                    float curl=j<3?10:j<9?4:11+Mathf.Max(guard,Mathf.Max(cast,reach))*37;
                    if(j<3)curl+=guard*22;
                    if(j>=6&&j<9)curl+=guard*28*(1-sealPhase);
                    Offset(l.fingers[j],0,0,-s*(curl+strike*43)*(j%3==0?.55f:1));
                }
                Shape(i+2,lift);
            }
            if(target)motion.LookAtPoint(target.position,.76f);
            Shape(0,-yaw/77);Shape(1,yaw/77);Shape(4,Mathf.Max(cast,aim));
            Shape(5,ride?1:0);Shape(6,Mathf.Max(stream,stretch));Shape(7,guard);
        }

        internal static void Solve(Transform a,Transform b,Transform c,Vector3 goal,Vector3 pole,float weight)
        {
            Vector3 line=goal-a.position;
            if(line.sqrMagnitude<1e-8f)return;
            float upper=Vector3.Distance(a.position,b.position),lower=Vector3.Distance(b.position,c.position);
            float distance=Mathf.Clamp(line.magnitude,Mathf.Abs(upper-lower)+.0001f,upper+lower-.0001f);
            Vector3 direction=line.normalized;
            Vector3 normal=Vector3.ProjectOnPlane(pole,direction);
            if(normal.sqrMagnitude<1e-6f)normal=Vector3.ProjectOnPlane(b.position-a.position,direction);
            float along=(upper*upper-lower*lower+distance*distance)/(2*distance);
            Vector3 joint=direction*along+normal.normalized*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
            Quaternion startA=a.localRotation,startB=b.localRotation;
            a.rotation=Quaternion.FromToRotation(b.position-a.position,joint)*a.rotation;
            b.rotation=Quaternion.FromToRotation(c.position-b.position,goal-b.position)*b.rotation;
            a.localRotation=Quaternion.Slerp(startA,a.localRotation,weight);
            b.localRotation=Quaternion.Slerp(startB,b.localRotation,weight);
        }
    }
}
