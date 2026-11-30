using UnityEngine;
using UnityEngine.UI;

namespace Mumi.SampleMultiplayer
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class JoseonLoadingSpinner : MaskableGraphic
    {
        protected override void Awake(){base.Awake();raycastTarget=false;}
        private void Update()=>rectTransform.localRotation=Quaternion.Euler(0,0,-Time.unscaledTime*180f);
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var center=rectTransform.rect.center;float outer=Mathf.Min(rectTransform.rect.width,rectTransform.rect.height)*.5f,inner=outer-3;
            const int segments=48;
            for(int i=0;i<segments;i++)
            {
                float a=i*Mathf.PI*2/segments,b=(i+1)*Mathf.PI*2/segments;
                var c=new Color(.9f,.86f,.76f,Mathf.Lerp(.10f,1f,i/(float)(segments-1)));
                var da=new Vector2(Mathf.Cos(a),Mathf.Sin(a));var db=new Vector2(Mathf.Cos(b),Mathf.Sin(b));
                int index=vh.currentVertCount;
                vh.AddVert(center+da*inner,c,Vector2.zero);vh.AddVert(center+da*outer,c,Vector2.zero);vh.AddVert(center+db*outer,c,Vector2.zero);vh.AddVert(center+db*inner,c,Vector2.zero);
                vh.AddTriangle(index,index+1,index+2);vh.AddTriangle(index,index+2,index+3);
            }
        }
    }
}
