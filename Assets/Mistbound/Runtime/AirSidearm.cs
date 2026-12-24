using UnityEngine;

namespace Mistbound
{
    // The scabbard follows the resolved chest. The free blade moves in the rider's
    // frame, independent of the foot sword, finger IK and the simulated projectiles.
    public sealed class AirSidearm : MonoBehaviour
    {
        public Transform sheath,blade,tip;
        AirEffects fx;
        float slide,swing,guard;

        public void Equip(AirEffects lights)
        {
            fx=lights;
            GetComponent<CombatRig>().backScabbard=true;
        }

        public void Pose(float extraction,float arc,float guarding)
        {
            slide=extraction;swing=arc;guard=guarding;
        }

        // CombatRig resolves the spine at execution order -10.
        void LateUpdate()
        {
            var socket=sheath.position;
            var start=sheath.TransformPoint(Vector3.back*(slide*(tip.localPosition.z+.045f)));
            var end=transform.TransformPoint(Vector3.Lerp(new Vector3(.19f,1.17f,1.05f),
                new Vector3(.81f,1.53f,.53f),guard));
            var aim=transform.rotation*Quaternion.Euler(74*guard,0,-65+guard*39);
            var rot=Quaternion.Slerp(sheath.rotation,aim,swing);
            // Clear the shoulder with the point before turning the hilt toward the seal.
            float sweep=4*swing*(1-swing);
            var point=Vector3.Lerp(start,end,swing)+transform.TransformVector(new Vector3(.38f,.27f,.08f))*sweep;
            blade.SetPositionAndRotation(point,rot);
            if(slide<=0)return;
            float flash=Mathf.Sin(slide*Mathf.PI);
            fx.Glow(socket,.22f,AirEffects.Gold,flash);
            fx.Glow(point,.13f,AirEffects.Gold,.46f*slide);
            fx.Beam(point,slide<1?socket:tip.position,.036f,AirEffects.Amber,.54f*slide);
            if(sweep>.01f)fx.Glow(tip.position,.22f,AirEffects.Amber,sweep*.75f);
        }
    }
}
