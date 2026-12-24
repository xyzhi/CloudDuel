using System;
using UnityEngine;

namespace Mistbound
{
    public enum ActorBody { Disciple, SpiritFox, SectMaster, JuniorSister, BladeMaster, RivalSwordsman }
    public enum ActorAction { Idle, Walk, Run, Attack, Hit, Death, Work, Interact, Cast }

    /// <summary>In-place visuals. The caller owns movement, targets and game rules.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Animator))]
    public sealed class ActorMotion : MonoBehaviour
    {
        [SerializeField] ActorBody body;
        [SerializeField] Transform primaryGrip, secondaryGrip, head, chest;
        Animator animator;
        Transform leftEye,rightEye;
        ActorAction locomotion;
        bool contacted, completed;
        int stateHash;

        public ActorBody Body => body;
        public Transform PrimaryGrip => primaryGrip;
        public Transform SecondaryGrip => secondaryGrip;
        public Transform Head => head;
        public Transform Chest => chest;
        public ActorAction Current { get; private set; }
        public event Action<ActorAction> Contact;
        public event Action<ActorAction> Finished;

        public static ActorMotion Spawn(ActorBody type, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            var prefab = Resources.Load<GameObject>("Mistbound/Actors/" + type);
            if (!prefab) throw new InvalidOperationException("Missing actor prefab " + type);
            return Instantiate(prefab, position, rotation, parent).GetComponent<ActorMotion>();
        }

        void Awake()
        {
            animator = GetComponent<Animator>();
            if(head){
                leftEye=head.Find("LeftEye");
                rightEye=head.Find("RightEye");
            }
            stateHash = Animator.StringToHash("Base Layer.Idle");
        }

        void OnEnable() => ResetPose();

        public void ResetPose()
        {
            if(leftEye&&rightEye)LookAtPoint(Vector3.zero,0);
            locomotion = ActorAction.Idle;
            Switch(locomotion, 0);
        }

        // The eye bones are aligned with Head at rest. Keep movement inside the
        // eyelids even when the target passes behind the actor.
        internal void LookAtPoint(Vector3 target,float weight)
        {
            if(!leftEye||!rightEye)return;
            void Track(Transform eye){
                var d=head.InverseTransformDirection(target-eye.position);
                float yaw=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
                float pitch=-Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg;
                float amount=Mathf.Clamp01(weight)*(1-Mathf.InverseLerp(65,110,Mathf.Abs(yaw)));
                eye.localRotation=Quaternion.Euler(Mathf.Clamp(pitch,-4,5)*amount,Mathf.Clamp(yaw,-8,8)*amount,0);
            }
            Track(leftEye);
            Track(rightEye);
        }

        // Speed in metres per second. Match the cadence to the external mover.
        public void Move(float speed)
        {
            if (!isActiveAndEnabled || Current == ActorAction.Death) return;
            locomotion = speed < .05f ? ActorAction.Idle : speed < 2.1f ? ActorAction.Walk : ActorAction.Run;
            float stride = locomotion == ActorAction.Run ? 3.2f : 1.25f;
            animator.SetFloat("Pace", locomotion == ActorAction.Idle ? 1f : Mathf.Clamp(speed / stride, .5f, 1.7f));
            if ((int)Current <= (int)ActorAction.Run && Current != locomotion)
                Switch(locomotion, .12f);
        }

        // Commands are one-shots. Only damage or death can interrupt another action.
        public bool TryPlay(ActorAction action)
        {
            if (!isActiveAndEnabled || Current == ActorAction.Death ||
                (int)action <= (int)ActorAction.Run || (int)action > (int)ActorAction.Cast) return false;
            if ((int)Current > (int)ActorAction.Run && action != ActorAction.Hit && action != ActorAction.Death)
                return false;
            Switch(action, Current == action ? 0f : .065f);
            return true;
        }

        void Switch(ActorAction action, float fade)
        {
            Current = action;
            contacted = completed = false;
            stateHash = Animator.StringToHash("Base Layer." + action);
            if (fade > 0) animator.CrossFadeInFixedTime(stateHash, fade, 0, 0);
            else animator.Play(stateHash, 0, 0);
        }

        public static float ContactPhase(ActorAction action)
        {
            switch (action)
            {
                case ActorAction.Attack: return .46f;
                case ActorAction.Work: return .57f;
                case ActorAction.Interact: return .55f;
                case ActorAction.Cast: return .62f;
                default: return float.PositiveInfinity;
            }
        }

        void LateUpdate()
        {
            if ((int)Current <= (int)ActorAction.Run) return;
            var info = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            if (info.fullPathHash != stateHash) return;
            var action = Current;
            if (!contacted && info.normalizedTime >= ContactPhase(action))
            {
                contacted = true;
                Contact?.Invoke(action);
                if (!isActiveAndEnabled || action != Current) return;
            }
            if (completed || info.normalizedTime < 1f) return;
            completed = true;
            if (action != ActorAction.Death) Switch(locomotion, .11f);
            Finished?.Invoke(action);
        }
    }
}
