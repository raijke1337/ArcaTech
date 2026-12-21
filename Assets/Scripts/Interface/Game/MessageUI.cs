using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.UI
{
    internal static class MessageUI
    {
        public static readonly Color32 Cyan = new(41,215,255,255);
        public static readonly Color32 Surface = new(15,20,31,242);
        public static readonly Color32 Edge = new(85,109,137,255);

        // Coordinates relative to the parent centre, in Canvas units.
        public static Rect SafeFrame(RectTransform root)
        {
            var size = ((RectTransform)root.parent).rect.size;
            var screen = new Vector2(Screen.width, Screen.height);
            var safe = Screen.safeArea;
            if (safe.width <= 0 || safe.height <= 0 || screen.x <= 0 || screen.y <= 0)
                return new Rect(-size * .5f, size);
            var units = new Vector2(size.x / screen.x, size.y / screen.y);
            var center = Vector2.Scale(safe.center - screen * .5f, units);
            var span = Vector2.Scale(safe.size, units);
            span.x = Mathf.Min(span.x, span.y * 16f / 9f);
            return new Rect(center - span * .5f, span);
        }

        public static float Grid(float value) => Mathf.Ceil(value / 8f) * 8f;

        public static void Prepare(Component host)
        {
            if (host.TryGetComponent<Image>(out var image)) image.enabled = false;
            foreach (Transform child in host.transform) child.gameObject.SetActive(false);
        }

        public static TerminalShellGraphic Shell(Transform parent)
        {
            var shell = new GameObject("Terminal", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<TerminalShellGraphic>();
            shell.gameObject.layer = parent.gameObject.layer;
            var r = shell.rectTransform;
            r.SetParent(parent,false);
            r.anchorMin = r.anchorMax = r.pivot = Vector2.up;
            shell.raycastTarget = false;
            shell.color = Surface;
            shell.SetAccent(Cyan);
            shell.SetCornerCut(12);
            return shell;
        }

        public static GameObject Headset(Transform parent)
        {
            var holder = Bar(parent,"Headset",16,16,48,48,Color.clear);
            holder.enabled = false;
            Vector2[] path = {
                new(4,29), new(6,19), new(14,11), new(23,9), new(32,11), new(40,19), new(42,29),
                new(40,19), new(39,2), new(28,10), new(18,10), new(7,2), new(6,19)
            };
            for (int i=1;i<path.Length;i++)
            {
                if (i==7) continue;
                var d = path[i]-path[i-1];
                var line = Bar(holder.transform,"Outline",path[i-1].x,path[i-1].y,d.magnitude+1,2.4f,Cyan);
                line.rectTransform.localRotation = Quaternion.Euler(0,0,-Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);
            }
            foreach (int x in new[]{1,36})
            {
                Bar(holder.transform,"Pad",x,27,10,16,Cyan);
                Bar(holder.transform,"Inset",x+2,29,6,12,Surface);
            }
            return holder.gameObject;
        }

        public static Image Bar(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.gameObject.layer = parent.gameObject.layer;
            var r = image.rectTransform;
            r.SetParent(parent,false);
            r.anchorMin = r.anchorMax = r.pivot = Vector2.up;
            r.anchoredPosition = new Vector2(x,-y);
            r.sizeDelta = new Vector2(w,h);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static TextMeshProUGUI Label(Transform parent, float x, float y, float w, float h, float size, string value)
        {
            var t = new GameObject("Label",typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            t.gameObject.layer = parent.gameObject.layer;
            var r = t.rectTransform;
            r.SetParent(parent,false);
            r.anchorMin = r.anchorMax = r.pivot = Vector2.up;
            r.anchoredPosition = new Vector2(x,-y);
            r.sizeDelta = new Vector2(w,h);
            t.font = Resources.Load<TMP_FontAsset>("Fonts/TT Supermolot Neue Trial Medium SDF") ?? TMP_Settings.defaultFontAsset;
            t.fontSize = size;
            t.color = new Color32(234,244,255,255);
            t.alignment = TextAlignmentOptions.MidlineLeft;
            t.raycastTarget = false;
            t.text = value;
            return t;
        }
    }
}
