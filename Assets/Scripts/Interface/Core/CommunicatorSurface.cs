using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.UI
{
    /// <summary>Shared chamfered surface for ARCA communicator windows.</summary>
    public sealed class CommunicatorSurface : MaskableGraphic
    {
        [SerializeField, Min(0f)] private float cornerCut = 14f;
        [SerializeField, Min(0f)] private float borderWidth = 1.5f;
        [SerializeField, Range(0f, 1f)] private float opacity = 1f;

        [SerializeField, Min(0)] float housingDepth;
        private readonly Vector2[] outerOutline = new Vector2[8];
        private readonly Vector2[] innerOutline = new Vector2[8];
        private UITheme theme;

        protected override void OnEnable()
        {
            base.OnEnable();
            theme = UITheme.Default;
            if (theme) theme.Changed += SetVerticesDirty;
        }

        protected override void OnDisable()
        {
            if (theme) theme.Changed -= SetVerticesDirty;
            theme = null;
            base.OnDisable();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect outer = GetPixelAdjustedRect();
            if (outer.width <= 0f || outer.height <= 0f) return;

            var palette = theme ? theme.Palette : null;
            Color top = palette != null ? palette.SecondarySurface : new Color32(32, 45, 67, 255);
            Color bottom = palette != null ? Color.Lerp(palette.BaseBackground, palette.PanelSurface, 0.45f)
                : new Color32(19, 27, 43, 255);
            Color edge = palette != null ? Color.Lerp(palette.PanelSurface, palette.TextSecondary, 0.48f)
                : new Color32(96, 116, 147, 255);
            top.a = bottom.a = opacity * color.a;
            edge.a = color.a;

            if (housingDepth > 0 && outer.width >= 144 && outer.height >= 64)
            {
                DrawHousing(mesh,outer,Mathf.Min(housingDepth,outer.height*.07f,outer.width*.1f),top,bottom,edge);
                return;
            }
            float limit = Mathf.Min(outer.width, outer.height) * 0.5f;
            float cut = Mathf.Min(cornerCut, limit);
            float stroke = Mathf.Min(borderWidth, limit);
            Rect inner = Rect.MinMaxRect(outer.xMin + stroke, outer.yMin + stroke,
                outer.xMax - stroke, outer.yMax - stroke);
            BuildOutline(outer, cut, outerOutline);
            BuildOutline(inner, Mathf.Max(0f, cut - stroke * (2f - Mathf.Sqrt(2f))), innerOutline);
            mesh.AddVert(inner.center, Color.Lerp(bottom, top, 0.5f), Vector2.zero);

            int points = outerOutline.Length;
            for (int i = 0; i < points; i++)
            {
                Vector2 innerPoint = innerOutline[i];
                mesh.AddVert(innerPoint, Color.Lerp(bottom, top, Mathf.InverseLerp(inner.yMin, inner.yMax, innerPoint.y)), Vector2.zero);
                mesh.AddVert(outerOutline[i], edge, Vector2.zero);
            }

            for (int i = 0; i < points; i++)
            {
                int inside = 1 + i * 2;
                int next = 1 + (i + 1) % points * 2;
                mesh.AddTriangle(0, inside, next);
                mesh.AddTriangle(inside, inside + 1, next + 1);
                mesh.AddTriangle(inside, next + 1, next);
            }
        }

        // Shared casing. Compact menu strips leave the full centre free for labels.
        private void DrawHousing(VertexHelper mesh, Rect bounds, float depth, Color top, Color bottom, Color edge)
        {
            Color light = theme ? theme.Palette.ArcaCyan : new Color32(41,215,255,255);
            Color black = new Color32(5,10,19,255);
            Color steel = Color.Lerp(top,edge,.55f);
            float side = depth * .68f;
            float cut = Mathf.Min(depth * .86f, bounds.height * .14f);
            Plate(mesh,bounds,cut,edge);
            Plate(mesh,Inset(bounds,2,2),cut-1,black);
            Rect casing = Inset(bounds,3,3);
            Plate(mesh,casing,cut-2,steel);
            var screen = Inset(bounds,side,depth);
            Plate(mesh,Inset(screen,-3,-3),cut*.5f+2,edge);
            Plate(mesh,Inset(screen,-2,-2),cut*.5f+1,black);
            Plate(mesh,screen,cut*.5f,Color.Lerp(bottom,black,.45f));

            float mid = bounds.center.x;
            float y = bounds.yMax;
            float span = Mathf.Min(bounds.width*.28f,depth*4);
            float h = depth*.35f;
            Plate(mesh,new Rect(mid-span*.5f,y-h-2,span,h+4),h*.45f,black);
            Plate(mesh,new Rect(mid-span*.5f+2,y-h,span-4,h),h*.4f,light);
            Plate(mesh,new Rect(mid-span*.5f+5,y-h+3,span-10,h-3),h*.25f,top);
            if (depth < 12) return;
            float unit = Mathf.Min(depth*.24f,bounds.width*.025f);
            for (int i=0;i<3;i++)
            {
                float x = bounds.xMin + side*1.55f + i*unit*2.8f;
                Plate(mesh,new Rect(x,y-depth*.62f,unit*2,unit*.85f),unit*.27f,black);
                x = bounds.xMax - side*1.55f - (1+i*1.8f)*unit;
                Plate(mesh,new Rect(x,y-depth*.62f,unit,unit),unit*.1f,light);
            }
            foreach (int dir in new[]{-1,1})
            {
                float x = mid + dir*(bounds.width*.5f-side*.42f);
                Plate(mesh,new Rect(x-side*.2f,bounds.center.y-depth,side*.4f,depth*2),side*.18f,black);
                Plate(mesh,new Rect(x-side*.12f,bounds.center.y-depth*.94f,side*.24f,depth*1.88f),side*.1f,light);
            }
        }

        static Rect Inset(Rect r, float x, float y) =>
            Rect.MinMaxRect(r.xMin+x,r.yMin+y,r.xMax-x,r.yMax-y);

        void Plate(VertexHelper mesh, Rect rect, float cut, Color tint)
        {
            if (rect.width <= 0 || rect.height <= 0) return;
            tint.a = opacity * color.a;
            BuildOutline(rect,Mathf.Max(0,cut),outerOutline);
            int start = mesh.currentVertCount;
            foreach (var v in outerOutline) mesh.AddVert(v,tint,Vector2.zero);
            for (int i=1;i<7;i++) mesh.AddTriangle(start,start+i,start+i+1);
        }

        private static void BuildOutline(Rect rect, float cut, Vector2[] points)
        {
            cut = Mathf.Min(cut, Mathf.Min(rect.width, rect.height) * 0.5f);
            points[0] = new Vector2(rect.xMax, rect.yMax - cut);
            points[1] = new Vector2(rect.xMax - cut, rect.yMax);
            points[2] = new Vector2(rect.xMin + cut, rect.yMax);
            points[3] = new Vector2(rect.xMin, rect.yMax - cut);
            points[4] = new Vector2(rect.xMin, rect.yMin + cut);
            points[5] = new Vector2(rect.xMin + cut, rect.yMin);
            points[6] = new Vector2(rect.xMax - cut, rect.yMin);
            points[7] = new Vector2(rect.xMax, rect.yMin + cut);
        }
    }
}
