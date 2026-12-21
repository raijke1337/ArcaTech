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
        [Tooltip("Цвет скобок свободного курсора, захвата врага и взаимодействия, а также рамки подсказки и фона клавиши.")]
        public Color blue = new Color32(40,86,196,255);
        [Tooltip("Цвет центральной точки при наведении на интерактивный объект.")]
        public Color highlight = new Color32(41,215,255,255);
        [Tooltip("Цвет точки и стрелок боевого захвата, рамки добивания и предупреждения о нехватке энергии.")]
        public Color alert = new Color32(255,82,104,255);
        [Tooltip("Тёмная обводка элементов прицела, фон подсказки и силуэт молнии.")]
        public Color ink = new Color32(16,19,29,255);
        [Tooltip("Цвет текста подсказки, обозначения клавиши и стрелок добивания.")]
        public Color light = new Color32(234,244,255,255);
        [Tooltip("Спрайт черепа над рамкой, когда врага можно добить.")]
        public Sprite skull;
        [Tooltip("Шрифт TextMesh Pro для клавиши и текста действия.")]
        public TMP_FontAsset font;
        [Tooltip("Ссылка на описание команды добивания. По совпадению с описанием на триггере прицел заменяет обычную подсказку черепом.")]
        public Description finisher;
        [Header("Canvas units")]
        [Tooltip("Расстояние от центра свободного курсора до скобок в единицах Canvas до пульсации.")]
        [Min(8)] public float freeRadius = 12;
        [Tooltip("Отступ с каждой стороны интерактивного объекта в единицах Canvas. Итоговый размер зависит от габаритов объекта и ограничений рамки.")]
        [Min(10)] public float interactionRadius = 18;
        [Tooltip("Радиус центральной точки при захвате врага и взаимодействии в единицах Canvas.")]
        [Min(1)] public float dotRadius = 4;
        [Tooltip("Базовая толщина скобок в единицах Canvas. При захвате врага и добивании скобки на единицу толще.")]
        [Min(1)] public float stroke = 3;
        [Tooltip("Отступ рамки от габаритов врага с каждой стороны в единицах Canvas. Применяется при захвате и добивании.")]
        [Min(0)] public float padding = 23;
        [Tooltip("Отношение ширины рамки к высоте при захвате, взаимодействии и добивании. 1 — квадрат, 1,5 — ширина в полтора раза больше высоты.")]
        [Range(.5f, 2f)] public float frameAspect = 1f;
        [Tooltip("Минимальные ширина (X) и высота (Y) рамки в единицах Canvas для небольших целей до пульсации.")]
        public Vector2 minFrame = new(96,80);
        [Tooltip("Предельные ширина (X) и высота (Y) рамки в единицах Canvas. При сохранении пропорций срабатывает первое достигнутое ограничение.")]
        public Vector2 maxFrame = new(360,210);
        [Tooltip("Зазор между рамкой взаимодействия и плашкой действия в единицах Canvas.")]
        [Min(4)] public float promptGap = 14;
        [Tooltip("Максимальная ширина части плашки с текстом действия без клавиши в единицах Canvas. Длинный текст сокращается многоточием.")]
        [Min(80)] public float maxTextWidth = 300;
        [Tooltip("Размер текста действия и клавиши в TextMesh Pro. Также задаёт высоту плашки.")]
        [Min(10)] public float fontSize = 18;
        [Tooltip("Сторона области значка добивания над рамкой в единицах Canvas. Пропорции спрайта сохраняются.")]
        [Min(16)] public float skullSize = 36;
        [Header("Timing (seconds)")]
        [Tooltip("Время раскрытия рамки при наведении на интерактивный объект, в секундах. Для врага используется Lock Expansion.")]
        [Min(0)] public float expansion = .14f;
        [Tooltip("Время появления яркой точки после раскрытия рамки взаимодействия, в секундах.")]
        [Min(0)] public float dotFade = .08f;
        [Tooltip("Время выезда подсказки действия, в секундах. Начинается после появления точки и сжатия рамки.")]
        [Min(0)] public float slide = .18f;
        [Tooltip("Длительность одной вспышки молнии при нехватке энергии, в секундах. Меньше — чаще мигание.")]
        [Min(.05f)] public float flashPeriod = .30f;
        [Tooltip("Количество вспышек молнии за одно предупреждение о нехватке энергии.")]
        [Range(1,5)] public int flashes = 2;

        [Header("Target lock (seconds)")]
        [Tooltip("Время раскрытия боевой рамки из центра цели, в секундах. После раскрытия появляются стрелки.")]
        [Min(0)] public float lockExpansion = .18f;
        [Tooltip("Время появления стрелок боевого захвата после раскрытия скобок, в секундах.")]
        [Min(0)] public float arrowFade = .10f;
        [Tooltip("Время возврата рамки к рабочему размеру после расширения, в секундах. Общее для врагов, взаимодействия и добивания.")]
        [Min(0)] public float lockSettle = .12f;
        [Tooltip("Дополнительное расширение при захвате до возврата к рабочему размеру. 0,12 — 12 %. При достижении лимита рамка слегка сжимается внутрь.")]
        [Range(0, .3f)] public float lockOvershoot = .12f;

        [Header("Idle and held pulse")]
        [Tooltip("Длительность одного полного цикла пульсации скобок, в секундах. Общая для свободного курсора и удержания цели.")]
        [Min(.1f)] public float pulsePeriod = 1.25f;
        [Tooltip("Насколько скобки сужаются при удержании врага, интерактивного объекта или цели добивания. 0,055 — 5,5 %. 0 отключает пульсацию.")]
        [Range(0, .2f)] public float heldPulse = .055f;
        [Tooltip("Насколько расширяются скобки свободного курсора при пульсации. 0,1 — 10 %. 0 отключает пульсацию.")]
        [Range(0, .2f)] public float freePulse = .10f;
        internal float pulseScale = 1f;

        internal Mode mode;
        internal float bracketProgress, arrowProgress;
        internal Vector2 radius;
        internal float dot, reveal, warning, panelWidth, keyWidth, height, side;
        private float entered, warned = -100;
        private Object context;
        private CrosshairGraphic art;
        private Image badge;
        private TextMeshProUGUI key, action, finisherKey;
        private TMP_SpriteAsset promptSpriteAsset;
        private RectTransform root;
        private Canvas hud;
        private bool ownsCursor, previousCursor;
        private Transform cachedTarget;
        private readonly List<Renderer> parts = new();
        public bool WarningActive => Time.unscaledTime-warned < flashPeriod*flashes;
        internal Rect FinisherKeyPlate { get; private set; }

        public void Warn()
        {
            if (!WarningActive) warned = Time.unscaledTime;
        }

        internal void SetPromptSpriteAsset(TMP_SpriteAsset spriteAsset)
        {
            promptSpriteAsset = spriteAsset;
            if (key) key.spriteAsset = spriteAsset;
            if (finisherKey) finisherKey.spriteAsset = spriteAsset;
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
            finisherKey = Child<TextMeshProUGUI>("Finisher Binding");
            foreach (var label in new[]{key,action,finisherKey})
            {
                label.font = font;
                label.fontSize = fontSize;
                label.alignment = TextAlignmentOptions.Center;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Ellipsis;
                label.color = light;
            }
            SetPromptSpriteAsset(promptSpriteAsset);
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

        public Vector2 FrameSize(Vector2 model, float extra = 1, bool interaction = false)
        {
            float aspect = Mathf.Clamp(frameAspect, .5f, 2f);
            float margin = interaction ? interactionRadius : padding;
            Vector2 desired = Vector2.Max(minFrame, model + Vector2.one * (margin * 2f));
            float height = Mathf.Max(desired.x / aspect, desired.y) * extra;
            float limit = Mathf.Min(maxFrame.x / aspect, maxFrame.y);
            height = Mathf.Max(48f / Mathf.Min(1f, aspect), Mathf.Min(height, limit));
            return new Vector2(height * aspect, height);
        }

        private static float Phase(float time,float duration) => time<0?0:duration<=0?1:Mathf.SmoothStep(0,1,time/duration);

        private Vector2 CaptureRadius(Vector2 model, float elapsed, float duration, bool interaction)
        {
            Vector2 resting = FrameSize(model, 1f, interaction) * .5f;
            Vector2 peak = FrameSize(model, 1f + lockOvershoot, interaction) * .5f;
            Vector2 start = interaction ? Vector2.one * freeRadius : Vector2.zero;
            if (elapsed < duration)
                return Vector2.Lerp(start, peak, Phase(elapsed, duration));

            float settle = Phase(elapsed - duration, lockSettle);
            // At the size cap there is no room to expand further. Pulse inward instead.
            float clipped = Mathf.Max(0, 1f + lockOvershoot - peak.y / resting.y);
            float dip = clipped * 2f * settle * (1f - settle);
            return Vector2.Lerp(peak, resting, settle) * (1f - dip);
        }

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
            bool interact = next==Mode.Interaction;
            bool finish = next==Mode.Finisher;
            bool acquiring = next == Mode.Locked;
            bracketProgress = acquiring ? Phase(t, lockExpansion) : 1f;
            arrowProgress = acquiring ? Phase(t - lockExpansion, arrowFade) : 1f;
            if (acquiring || interact)
                radius = CaptureRadius(model / scale, t, acquiring ? lockExpansion : expansion, interact);
            else if (finish)
                radius = FrameSize(model / scale, 1 + lockOvershoot * (1 - Phase(t, lockSettle))) * .5f;
            else
                radius = Vector2.one * freeRadius;
            // Only move the brackets. Keep the prompt, badge and alerts stationary.
            float delay = acquiring ? lockExpansion + Mathf.Max(lockSettle, arrowFade)
                : interact ? expansion + Mathf.Max(dotFade, lockSettle) + slide
                : finish ? lockSettle : 0f;
            float phase = Mathf.Max(0f, t - delay) / Mathf.Max(.1f, pulsePeriod);
            float wave = .5f - .5f * Mathf.Cos(phase * 2f * Mathf.PI);
            pulseScale = 1f + (next == Mode.Free ? freePulse : -heldPulse) * wave;
            dot = interact?Phase(t-expansion,dotFade):next==Mode.Locked?1:0;
            reveal = interact ? Phase(t - expansion - Mathf.Max(dotFade, lockSettle), slide) : 0;
            warning = WarningActive ? .55f+.45f*Mathf.Cos((Time.unscaledTime-warned)*2*Mathf.PI/flashPeriod):0;
            badge.enabled = finish;
            finisherKey.enabled = finish && !string.IsNullOrEmpty(binding);
            FinisherKeyPlate = default;
            if (finish)
            {
                badge.rectTransform.sizeDelta = Vector2.one*skullSize;
                badge.rectTransform.anchoredPosition = Vector2.up*(radius.y+skullSize*.5f+3);
                if (finisherKey.enabled)
                {
                    if (finisherKey.text != binding)
                    {
                        finisherKey.text = binding;
                        finisherKey.rectTransform.sizeDelta =
                            new Vector2(finisherKey.preferredWidth + 12f, skullSize);
                    }
                    float offset = skullSize * .5f + 8f + finisherKey.rectTransform.sizeDelta.x * .5f;
                    float direction = pointer.x - (offset + finisherKey.rectTransform.sizeDelta.x * .5f) * scale
                        < camera.pixelRect.xMin ? 1f : -1f;
                    finisherKey.rectTransform.anchoredPosition =
                        badge.rectTransform.anchoredPosition + Vector2.right * (direction * offset);
                    Vector2 size = finisherKey.rectTransform.sizeDelta;
                    FinisherKeyPlate = new Rect(finisherKey.rectTransform.anchoredPosition - size * .5f, size);
                }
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
