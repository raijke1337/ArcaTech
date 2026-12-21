using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.UI
{
    // One UI mesh. Only bracket positions scale with the projected target.
    public sealed class CrosshairGraphic : MaskableGraphic
    {
        internal CrosshairComponent style;
        private VertexHelper mesh;
        private void Tri(Vector2 a,Vector2 b,Vector2 c,Color tint)
        {
            int v=mesh.currentVertCount;
            mesh.AddVert(a,tint,Vector2.zero);
            mesh.AddVert(b,tint,Vector2.zero);
            mesh.AddVert(c,tint,Vector2.zero);
            mesh.AddTriangle(v,v+1,v+2);
        }

        private void Line(Vector2 a,Vector2 b,float width,Color tint)
        {
            Vector2 dir=(b-a).normalized;
            Vector2 n=Vector2.Perpendicular(dir)*width*.5f;
            a-=dir*width*.18f;
            b+=dir*width*.18f;
            Tri(a+n,b+n,b-n,tint);
            Tri(a+n,b-n,a-n,tint);
        }

        private void Disc(Vector2 p,float r,Color color)
        {
            Vector2 prev=Vector2.right*r;
            for(int i=1;i<=20;i++)
            {
                float a=i*Mathf.PI/10;
                Vector2 next=new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r;
                Tri(p,p+prev,p+next,color);
                prev=next;
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!style) return;
            mesh=vh;
            var s=style;
            bool finish=s.mode==CrosshairComponent.Mode.Finisher;
            bool target=finish || s.mode==CrosshairComponent.Mode.Locked;
            Color accent=finish?s.alert:s.blue;
            Color halo=s.alert;
            halo.a=.14f;
            for(int i=0;i<4;i++)
            {
                Vector2 up=i==0?Vector2.up:i==1?Vector2.right:i==2?Vector2.down:Vector2.left;
                Vector2 right=Vector2.Perpendicular(up);
                Vector2 p=up*(i%2==0?s.radius.y:s.radius.x)*s.pulseScale;
                float span=target?9*s.bracketProgress:s.mode==CrosshairComponent.Mode.Interaction?Mathf.Min(8, s.radius.x*.3f):3;
                float bend=target?8*s.bracketProgress:span;
                Vector2 a=p-right*span,b=p+right*span;
                for(int pass=finish?3:1;pass>=0;pass--)
                {
                    Color tint=pass>1?halo:pass==1?s.ink:accent;
                    float width=(s.stroke+(target?1:0)+(pass>1?pass*4:pass*2))*s.bracketProgress;
                    Line(a,b,width,tint);
                    Line(a,a-(right+up)*bend,width,tint);
                    Line(b,b+(right-up)*bend,width,tint);
                }
                if (!target || s.arrowProgress <= 0) continue;
                Color outline = s.ink;
                Color arrow = finish ? s.light : s.alert;
                outline.a *= s.arrowProgress;
                arrow.a *= s.arrowProgress;
                p += up * (5f * (1f - s.arrowProgress));
                Tri(p-up*5-right*8,p-up*5+right*8,p-up*16,outline);
                Tri(p-up*7-right*5,p-up*7+right*5,p-up*14,arrow);
            }
            if (finish)
            {
                for(int i=1;i<=3;i++) Disc(Vector2.up*(s.radius.y+s.skullSize*.5f+3),s.skullSize*.5f+i*2,halo);
                Rect plate = s.FinisherKeyPlate;
                if (plate.width > 0f)
                {
                    Vector2 bottomLeft = plate.min;
                    Vector2 topLeft = new(plate.xMin, plate.yMax);
                    Vector2 topRight = plate.max;
                    Vector2 bottomRight = new(plate.xMax, plate.yMin);
                    Tri(bottomLeft, topLeft, topRight, s.ink);
                    Tri(bottomLeft, topRight, bottomRight, s.ink);
                    Line(bottomLeft, topLeft, 2, s.alert);
                    Line(topLeft, topRight, 2, s.alert);
                    Line(topRight, bottomRight, 2, s.alert);
                    Line(bottomRight, bottomLeft, 2, s.alert);
                }
            }
            if (s.dot>0)
            {
                Disc(Vector2.zero,(s.dotRadius+1)*s.dot,s.ink);
                Disc(Vector2.zero,s.dotRadius*s.dot,target?s.alert:s.highlight);
            }
            if (s.reveal>0)
            {
                float l=s.radius.x+s.promptGap, w=s.panelWidth*s.reveal;
                if (s.side<0) l=-l-w;
                float h=s.height*.5f,cut=Mathf.Min(9,w*.25f);
                Vector2 a=new(l,-h), b=new(l,h), c=new(l+w-cut,h), d=new(l+w,h-cut), e=new(l+w,-h);
                Tri(a,b,c,s.ink); Tri(a,c,d,s.ink); Tri(a,d,e,s.ink);
                Line(b,c,2,s.blue); Line(c,d,2,s.blue); Line(d,e,2,s.blue); Line(e,a,2,s.blue);
                float k=s.keyWidth*s.reveal;
                Tri(a,b,b+Vector2.right*k,s.blue); Tri(a,b+Vector2.right*k,a+Vector2.right*k,s.blue);
            }
            if (s.warning>0)
            {
                Vector2 p=new(finish?s.skullSize+8:0,s.radius.y+24);
                Color flash=s.alert;
                flash.a=s.warning;
                Vector2 x=Vector2.right*16,y=Vector2.up*16;
                Tri(p-x,p+y,p+x,flash); Tri(p-x,p-y,p+x,flash);
                Tri(p+new Vector2(4,11),p+new Vector2(-7,-2),p+new Vector2(1,-2),s.ink);
                Tri(p+new Vector2(-4,-11),p+new Vector2(7,2),p+new Vector2(-1,2),s.ink);
            }
            mesh=null;
        }
    }
}
