using UnityEngine;

namespace Mistbound
{
    // Only attached to the temporary, perspective prologue camera.
    [RequireComponent(typeof(Camera))]
    public sealed class AirLens : MonoBehaviour
    {
        Material grade;
        float impact;
        Vector4 settings;
        void Awake()
        {
            GetComponent<Camera>().depthTextureMode|=DepthTextureMode.Depth;
            var shader=Resources.Load<Shader>("Mistbound/SkyDuel/AirLens");
            if(shader&&shader.isSupported)grade=new Material(shader);
        }

        public void Frame(float distance,float speed,float hit,float dt)
        {
            impact=Mathf.Max(hit,impact-dt*5);
            settings=new Vector4(distance,speed,impact,1);
        }

        void OnRenderImage(RenderTexture source,RenderTexture dest)
        {
            if(!grade){Graphics.Blit(source,dest);return;}
            var small=RenderTexture.GetTemporary(Mathf.Max(1,source.width/4),Mathf.Max(1,source.height/4),0,source.format);
            var blur=RenderTexture.GetTemporary(small.width,small.height,0,source.format);
            try{
                small.filterMode=blur.filterMode=FilterMode.Bilinear;
                Graphics.Blit(source,small);
                Graphics.Blit(small,blur,grade,0);
                grade.SetTexture("_Soft",blur);
                grade.SetVector("_Shot",settings);
                Graphics.Blit(source,dest,grade,1);
            }finally{
                RenderTexture.ReleaseTemporary(blur);RenderTexture.ReleaseTemporary(small);
            }
        }
        void OnDestroy(){if(grade)Destroy(grade);}
    }
}
