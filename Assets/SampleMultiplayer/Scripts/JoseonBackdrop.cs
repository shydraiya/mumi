using UnityEngine;
using UnityEngine.UI;

namespace Mumi.SampleMultiplayer
{
    // Resolution-independent decoration: mountains, roof lines and a quiet paper grain.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class JoseonBackdrop : MaskableGraphic
    {
        public bool paper;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;
            if(paper)
            {
                var random=new System.Random(3107);
                for(int i=0;i<350;i++)
                {
                    float x=r.xMin+(float)random.NextDouble()*r.width,y=r.yMin+(float)random.NextDouble()*r.height;
                    Quad(vh,new Vector2(x,y),new Vector2(x+1+(float)random.NextDouble()*18,y+.6f),new Color(.30f,.24f,.12f,.025f));
                }
                return;
            }
            Mountain(vh,r,new[]{.12f,.23f,.18f,.37f,.27f,.44f,.33f,.47f,.36f,.27f,.36f,.19f,.28f},new Color(.16f,.23f,.24f,.65f),.05f);
            Mountain(vh,r,new[]{.08f,.13f,.26f,.18f,.32f,.20f,.28f,.18f,.32f,.25f,.17f,.23f,.10f},new Color(.09f,.17f,.19f,.90f),0);
            Mountain(vh,r,new[]{.05f,.12f,.09f,.16f,.10f,.14f,.09f,.18f,.12f,.13f,.08f,.11f,.05f},new Color(.035f,.085f,.10f,1),0);
            // Silhouette of a tiled roof along the bottom edge.
            float w=r.width*.24f,x0=r.xMin+r.width*.1f,y0=r.yMin+r.height*.11f;
            var c=new Color(.02f,.055f,.065f,.9f);
            Triangle(vh,new Vector2(x0-w*.1f,y0),new Vector2(x0+w*.5f,y0+w*.20f),new Vector2(x0+w*1.1f,y0),c);
            Quad(vh,new Vector2(x0,y0-r.height*.1f),new Vector2(x0+w,y0),c);
            for(int i=0;i<5;i++)Quad(vh,new Vector2(x0+w*i/4f,y0),new Vector2(x0+w*i/4f+2,y0+r.height*.025f),c);
        }
        private static void Mountain(VertexHelper vh,Rect r,float[] heights,Color c,float lift)
        {
            for(int i=0;i<heights.Length-1;i++)
            {
                float x=r.xMin+r.width*i/(heights.Length-1),next=r.xMin+r.width*(i+1)/(heights.Length-1);
                var a=new Vector2(x,r.yMin+r.height*(heights[i]+lift));var b=new Vector2(next,r.yMin+r.height*(heights[i+1]+lift));
                Triangle(vh,new Vector2(x,r.yMin),a,b,c);Triangle(vh,new Vector2(x,r.yMin),b,new Vector2(next,r.yMin),c);
            }
        }
        private static void Quad(VertexHelper vh,Vector2 min,Vector2 max,Color c)
        {Triangle(vh,min,new Vector2(min.x,max.y),max,c);Triangle(vh,min,max,new Vector2(max.x,min.y),c);}
        private static void Triangle(VertexHelper vh,Vector2 a,Vector2 b,Vector2 c,Color color)
        {int index=vh.currentVertCount;vh.AddVert(a,color,Vector2.zero);vh.AddVert(b,color,Vector2.zero);vh.AddVert(c,color,Vector2.zero);vh.AddTriangle(index,index+1,index+2);}
    }
}
