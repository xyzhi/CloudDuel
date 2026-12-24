using UnityEngine;

namespace Mistbound
{
    // Per-instance parameters only. All other actors keep their original materials.
    [DefaultExecutionOrder(80)]
    public sealed class AirExpression : MonoBehaviour
    {
        public float blink,talk,smile;
        public Transform focus;
        public float focusWeight;
        public Color lightColor;
        ActorMotion actor;
        SkinnedMeshRenderer[] skins;
        MaterialPropertyBlock block;
        void Awake()
        {
            actor=GetComponent<ActorMotion>();
            skins=GetComponentsInChildren<SkinnedMeshRenderer>(true);
            block=new MaterialPropertyBlock();
        }
        public static float Blink(float t,float at)=>Mathf.SmoothStep(1,0,Mathf.Clamp01(Mathf.Abs(t-at)/.115f));
        public void Speak(float t,bool speaking)
        {
            talk=speaking?Mathf.Max(0,Mathf.Sin(29*t)*.6f+.38f+.2f*Mathf.Sin(13*t)):0;
        }
        public void Dialogue(float t,bool speaking,bool senior)
        {
            blink=senior?Blink(t,29.03f)+Blink(t,34.85f)+Blink(t,39.51f)+Blink(t,46.26f)+Blink(t,52.12f):
                Blink(t,14.4f)+Blink(t,16.88f)+Blink(t,24.92f)+Blink(t,31.7f)+Blink(t,34.5f)+Blink(t,40.5f)+Blink(t,42.22f)+Blink(t,47.7f)+Blink(t,51.4f);
            Speak(t,speaking);
            if(!senior)smile=Mathf.InverseLerp(44.85f,46,t);
        }
        void LateUpdate()
        {
            if(!actor.Head)return;
            if(focus)actor.LookAtPoint(focus.TransformPoint(0,.09f,.08f),focusWeight);
            foreach(var skin in skins){
                skin.GetPropertyBlock(block);
                block.SetVector("_Acting",new Vector4(blink,talk,smile,1));
                block.SetMatrix("_HeadSpace",actor.Head.worldToLocalMatrix);
                block.SetColor("_SpellLight",lightColor);
                skin.SetPropertyBlock(block);
            }
        }
    }
}
