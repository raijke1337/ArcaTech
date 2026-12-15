using System.Collections.Generic;
using Arcatech.Texts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.UI
{
    public sealed class CrosshairComponent : MonoBehaviour
    {
        public enum Mode { Free, Locked, Interaction, Finisher }
        public BaseGameEntityComponent CurrentTarget { get; set; }
        [Header("Visuals")]
        public Color blue = new Color32(40,86,196,255);
        public Color highlight = new Color32(41,215,255,255);
        public Color alert = new Color32(255,82,104,255);
        public Color ink = new Color32(16,19,29,255);
        public Color light = new Color32(234,244,255,255);
        public Sprite skull;
        public TMP_FontAsset font;
        public Description finisher;
        [Header("Canvas units")]
        [Min(8)] public float freeRadius = 12;
        [Min(10)] public float interactionRadius = 18;
        [Min(1)] public float dotRadius = 4;
        [Min(1)] public float stroke = 3;
        [Min(0)] public float padding = 23;
        [Tooltip("Fixed width / height of the lock and finisher frames. Both size limits apply.")]
        [Range(.5f, 2f)] public float frameAspect = 1f;
        public Vector2 minFrame = new(96,80);
        public Vector2 maxFrame = new(360,210);
        [Min(4)] public float promptGap = 14;
        [Min(80)] public float maxTextWidth = 300;
        [Min(10)] public float fontSize = 18;
        [Min(16)] public float skullSize = 36;
        [Header("Timing (seconds)")]
        [Min(0)] public float expansion = .14f;
        [Min(0)] public float dotFade = .08f;
        [Min(0)] public float slide = .18f;
        [Min(.05f)] public float flashPeriod = .30f;
        [Range(1,5)] public int flashes = 2;

        [Header("Target lock (seconds)")]
        [Min(0)] public float lockExpansion = .18f;
        [Min(0)] public float arrowFade = .10f;

        internal Mode mode;
        internal float bracketProgress, arrowProgress;
        internal Vector2 radius;
        internal float dot, reveal, warning, panelWidth, keyWidth, height, side;
        private float entered, warned = -100;
        private Object context;
        private CrosshairGraphic art;
        private Image badge;
        private TextMeshProUGUI key, action;
        private RectTransform root;
        private Canvas hud;
        private bool ownsCursor, previousCursor;
        private Transform cachedTarget;
        private readonly List<Renderer> parts = new();
        public bool WarningActive => Time.unscaledTime-warned < flashPeriod*flashes;

        public void Warn()
        {
            if (!WarningActive) warned = Time.unscaledTime;
        }

        public void Hide()
        {
            RestoreCursor();
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            RestoreCursor();
            context = null;
            mode = Mode.Free;
            cachedTarget = null;
            parts.Clear();
        }

        private void RestoreCursor()
        {
            if (ownsCursor) Cursor.visible = previousCursor;
            ownsCursor = false;
        }

        private T Child<T>(string label) where T : Graphic
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer));
            go.layer = gameObject.layer;
            go.transform.SetParent(transform,false);
            var view = go.AddComponent<T>();
            view.raycastTarget = false;
            return view;
        }

        private void Build()
        {
            root = (RectTransform)transform;
            hud = GetComponentInParent<Canvas>().rootCanvas;
            art = Child<CrosshairGraphic>("Reticle");
            art.style = this;
            badge = Child<Image>("Finisher");
            badge.sprite = skull;
            badge.preserveAspect = true;
            var outline = badge.gameObject.AddComponent<Outline>();
            outline.effectColor = ink;
            outline.effectDistance = new Vector2(1,-1);
            key = Child<TextMeshProUGUI>("Binding");
            action = Child<TextMeshProUGUI>("Action");
            foreach (var label in new[]{key,action})
            {
                label.font = font;
                label.fontSize = fontSize;
                label.alignment = TextAlignmentOptions.Center;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Ellipsis;
                label.color = light;
            }
        }

        // Ignore transient particles, trails and UI when measuring the visible model.
        private bool Project(Camera camera, Transform subject, Vector3 anchor, out Vector2 position, out Vector2 size)
        {
            Vector3 center = camera.WorldToScreenPoint(anchor);
            position = center;
            size = Vector2.zero;
            if (center.z <= camera.nearClipPlane) return false;
            if (cachedTarget != subject)
            {
                cachedTarget = subject;
                subject.GetComponentsInChildren(true,parts);
            }
            Vector2 lo = Vector2.positiveInfinity, hi = Vector2.negativeInfinity;
            foreach (var part in parts)
            {
                if (!(part is MeshRenderer || part is SkinnedMeshRenderer || part is SpriteRenderer)
                    || !part || !part.enabled || !part.gameObject.activeInHierarchy ||
                    (camera.cullingMask & (1 << part.gameObject.layer)) == 0) continue;
                Bounds b = part.localBounds;
                Matrix4x4 matrix = part.localToWorldMatrix;
                for (int n=0;n<8;n++)
                {
                    Vector3 corner = new((n&1)==0?b.min.x:b.max.x,(n&2)==0?b.min.y:b.max.y,(n&4)==0?b.min.z:b.max.z);
                    Vector3 p = camera.WorldToScreenPoint(matrix.MultiplyPoint3x4(corner));
                    if (p.z <= camera.nearClipPlane) continue;
                    lo = Vector2.Min(lo,p);
                    hi = Vector2.Max(hi,p);
                }
            }
            if (hi.x > lo.x)
            {
                // The model can be asymmetric. Keep the projected EffectSpawn as the aim point.
                size = 2f * Vector2.Max(hi - position, position - lo);
            }
            return true;
        }

        public Vector2 FrameSize(Vector2 model, float extra = 1)
        {
            float aspect = Mathf.Clamp(frameAspect, .5f, 2f);
            Vector2 desired = Vector2.Max(minFrame, model + Vector2.one * (padding * 2f));
            float height = Mathf.Max(desired.x / aspect, desired.y) * extra;
            float limit = Mathf.Min(maxFrame.x / aspect, maxFrame.y);
            height = Mathf.Max(48f / Mathf.Min(1f, aspect), Mathf.Min(height, limit));
            return new Vector2(height * aspect, height);
        }

        private static float Phase(float time,float duration) => time<0?0:duration<=0?1:Mathf.SmoothStep(0,1,time/duration);

        public void Present(Mode next, Camera camera, Vector2 pointer, bool mouse, Transform subject = null,
            Vector3 anchor = default, string binding = "", string caption = "", Object source = null)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (!art) Build();
            if (mouse && !ownsCursor) { previousCursor = Cursor.visible; ownsCursor = true; }
            if (mouse) Cursor.visible = false;
            else RestoreCursor();

            Vector2 model = default;
            if (subject && !Project(camera,subject,anchor,out pointer,out model))
            {
                if (!mouse) { Hide(); return; }
                pointer = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
                next = Mode.Free;
            }
            Camera ui = hud.renderMode==RenderMode.ScreenSpaceOverlay?null:hud.worldCamera;
            var parent = (RectTransform)root.parent;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,pointer,ui,out var local))
            { Hide(); return; }
            root.localPosition = new Vector3(local.x,local.y,0);
            float scale = Mathf.Max(.001f,hud.scaleFactor*Mathf.Abs(root.lossyScale.x/hud.transform.lossyScale.x));
            Object identity = source ? source : subject;
            if (mode!=next || context!=identity)
            {
                entered = Time.unscaledTime;
                context = identity;
                mode = next;
            }
            float t = Time.unscaledTime-entered;
            float expand = Phase(t,expansion);
            bool interact = next==Mode.Interaction;
            bool finish = next==Mode.Finisher;
            bool acquiring = next == Mode.Locked;
            bracketProgress = acquiring ? Phase(t, lockExpansion) : 1f;
            arrowProgress = acquiring ? Phase(t - lockExpansion, arrowFade) : 1f;
            if (acquiring)
                radius = FrameSize(model / scale) * (.5f * bracketProgress);
            else if (finish)
                radius = FrameSize(model / scale, 1 + .14f * (1 - expand)) * .5f;
            else
                radius = Vector2.one * (interact ? Mathf.Lerp(freeRadius, interactionRadius, expand) : freeRadius);
            dot = interact?Phase(t-expansion,dotFade):next==Mode.Locked?1:0;
            reveal = interact?Phase(t-expansion-dotFade,slide):0;
            warning = WarningActive ? .55f+.45f*Mathf.Cos((Time.unscaledTime-warned)*2*Mathf.PI/flashPeriod):0;
            badge.enabled = finish;
            if (finish)
            {
                badge.rectTransform.sizeDelta = Vector2.one*skullSize;
                badge.rectTransform.anchoredPosition = Vector2.up*(radius.y+skullSize*.5f+3);
            }
            key.enabled = action.enabled = reveal>0;
            if (interact)
            {
                if (key.text!=binding || action.text!=caption || panelWidth==0)
                {
                    key.text = binding;
                    action.text = caption;
                    height = fontSize+16;
                    keyWidth = Mathf.Max(height,key.preferredWidth+14);
                    panelWidth = keyWidth+Mathf.Min(maxTextWidth,action.preferredWidth+24);
                }
                float offset = radius.x+promptGap;
                side = pointer.x+(panelWidth+offset+4)*scale>Screen.width ? -1:1;
                float left = side>0 ? offset : -offset-panelWidth*reveal;
                float slot = keyWidth*reveal;
                key.rectTransform.sizeDelta = new Vector2(slot,height);
                action.rectTransform.sizeDelta = new Vector2((panelWidth-keyWidth)*reveal,height);
                key.rectTransform.anchoredPosition = Vector2.right*(left+slot*.5f);
                action.rectTransform.anchoredPosition = Vector2.right*(left+(panelWidth+keyWidth)*reveal*.5f);
                key.alpha = action.alpha = Mathf.Clamp01((reveal-.65f)/.35f);
            }
            art.SetVerticesDirty();
        }
    }
}
