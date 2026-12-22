using Arcatech.Managers;
using Arcatech.Stats;
using Arcatech.Units.Control;
using Arcatech.Usables;
using Arcatech.Texts;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Arcatech.UI
{
    public sealed class TerminalActionSlot : MonoBehaviour
    {
        [SerializeField] private TerminalShellGraphic shell;
        [SerializeField] private Image icon;
        [SerializeField] private Graphic energyHatch;
        [SerializeField] private ResourceBarGraphic cooldownArc;
        [SerializeField] private ResourceBarGraphic charges;
        [SerializeField] private Image keyPlate;
        [SerializeField] private TextMeshProUGUI key;
        [SerializeField] private InputPrompt prompt;
        [SerializeField] private Shader bindingGlyphShader;
        [Header("Indicator colors")]
        [SerializeField] private UIColorRole readyIndicatorRole = UIColorRole.ArcaCyan;
        [SerializeField] private UIColorRole unavailableIndicatorRole = UIColorRole.Locked;
        [SerializeField] private UIColorRole missingEnergyIndicatorRole = UIColorRole.AlertRed;
        [SerializeField] private UIColorRole rechargingIndicatorRole = UIColorRole.CrystalAmber;
        [Header("Hotkey plate")]
        [SerializeField, Min(0f)] private float keyWidthPadding = 8f;
        [SerializeField, Min(1f)] private float minimumKeyWidth = 32f;
        [SerializeField, Min(0f)] private float keyRightPadding = 3f;

        private readonly ArcatechPalette fallback = new();
        private IUsable usable;
        private IActionIconContent chargeView;
        private bool inspecting;
        private EntityStatsComponent stats;
        private UnitInputsComponent inputs;
        private UnitActionType action;
        private string actionPath;
        private InputActionAsset actions;
        private InputAction inputAction;
        private string fittedKey;
        private int displayedCapacity = -1;
        private TMP_SpriteAsset neutralGlyphs;
        private Material neutralGlyphMaterial;

        internal void Bind(UnitActionType type, IUsable content, EntityStatsComponent ownerStats,
            UnitInputsComponent ownerInputs, bool inspection = false)
        {
            inspecting = inspection;
            action = type;
            usable = content;
            chargeView = content;
            stats = ownerStats;
            inputs = ownerInputs;
            BindVisuals(type, content.Description);
        }

        internal void BindInspection(UnitActionType type, SerializedUsableStrategy config)
        {
            inspecting = true;
            action = type;
            usable = null;
            chargeView = config.settings.charge ? config.settings.charge.Deserialize() : null;
            stats = null;
            inputs = null;
            BindVisuals(type, config.description);
        }

        private void BindVisuals(UnitActionType type, Description description)
        {
            UIReferences.ActionPaths.TryGetValue(type, out actionPath);
            actions = null;
            inputAction = null;
            icon.sprite = description?.Picture;
            icon.enabled = icon.sprite;
            prompt.Bind(actionPath);
            Refresh();
        }

        private void LateUpdate()
        {
            if (usable != null || inspecting) Refresh();
        }

        private void OnDestroy()
        {
            if (neutralGlyphs) Destroy(neutralGlyphs);
            if (neutralGlyphMaterial) Destroy(neutralGlyphMaterial);
        }

        private void ApplyGlyphTint()
        {
            if (!bindingGlyphShader || !key.spriteAsset) return;
            if (!neutralGlyphs)
            {
                var source = key.spriteAsset;
                neutralGlyphMaterial = new Material(bindingGlyphShader) { mainTexture = source.spriteSheet };
                neutralGlyphs = Instantiate(source);
                neutralGlyphs.material = neutralGlyphMaterial;
            }
            if (key.spriteAsset != neutralGlyphs) key.spriteAsset = neutralGlyphs;
        }

        private void Refresh()
        {
            var theme = UITheme.Default;
            var palette = theme ? theme.Palette : fallback;
            Color readyIndicatorColor = UITheme.GetColor(palette, readyIndicatorRole, fallback.ArcaCyan);
            Color unavailableIndicatorColor = UITheme.GetColor(palette, unavailableIndicatorRole, fallback.Locked);
            Color missingEnergyIndicatorColor = UITheme.GetColor(palette, missingEnergyIndicatorRole, fallback.AlertRed);
            Color rechargingIndicatorColor = UITheme.GetColor(palette, rechargingIndicatorRole, fallback.CrystalAmber);
            var gateway = PlayerInputGateway.Instance;
            var liveActions = gateway ? gateway.Actions : null;
            if (liveActions != actions)
            {
                actions = liveActions;
                inputAction = actions && !string.IsNullOrEmpty(actionPath) ? actions.FindAction(actionPath) : null;
            }

            bool missingEnergy = false;
            bool affordable = !stats || stats.CanApplyCost(usable.GetCost, out missingEnergy);
            bool ready = inspecting || affordable && inputAction is { enabled: true } && inputs &&
                inputs.CanStartUsable(usable, action);
            int capacity = Mathf.Max(0, chargeView?.MaxCharges ?? 0);
            int count = Mathf.Clamp(chargeView?.CurrentCharges ?? 0, 0, capacity);
            float duration = chargeView?.Cooldown ?? 0f;
            float remaining = chargeView?.CurrentCooldown ?? 0f;
            bool recovering = duration > 0f && remaining > 0f;
            bool pulseLit = Mathf.Repeat(Time.unscaledTime, 0.6f) < 0.3f;
            Color indicatorColor = missingEnergy ? missingEnergyIndicatorColor :
                recovering ? (pulseLit ? rechargingIndicatorColor : unavailableIndicatorColor) :
                ready ? readyIndicatorColor : unavailableIndicatorColor;

            ApplyGlyphTint();
            key.color = ready ? palette.TextPrimary : palette.TextSecondary;
            icon.color = ready ? Color.white : new Color(0.64f, 0.66f, 0.70f, 1f);
            energyHatch.enabled = missingEnergy && icon.sprite;
            energyHatch.color = missingEnergyIndicatorColor;
            shell.SetAccent(indicatorColor);
            keyPlate.color = palette.BaseBackground;

            if (fittedKey != key.text)
            {
                fittedKey = key.text;
                float maxWidth = Mathf.Max(1f, ((RectTransform)transform).rect.width -
                    keyPlate.rectTransform.anchoredPosition.x - keyRightPadding);
                float width = Mathf.Clamp(key.GetPreferredValues(fittedKey, float.PositiveInfinity,
                    key.rectTransform.rect.height).x + keyWidthPadding, Mathf.Min(minimumKeyWidth, maxWidth), maxWidth);
                keyPlate.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            }

            cooldownArc.enabled = recovering;
            cooldownArc.color = indicatorColor;
            float progress = recovering ? 1f - Mathf.Clamp01(remaining / duration) : 0f;
            cooldownArc.SetProgress(progress, progress);

            charges.enabled = capacity > 0;
            if (capacity <= 0) return;
            // The common bar supports up to 64 visible segments. Map larger capacities to the
            // display range so the next lit segment still blinks as a whole.
            int segments = Mathf.Min(capacity, 64);
            if (displayedCapacity != segments)
            {
                displayedCapacity = segments;
                charges.Configure(ResourceBarGraphic.Shape.Segmented, segments);
            }

            int lit = (int)((long)count * segments / capacity);
            if (recovering && lit < segments && pulseLit) lit++;
            charges.color = indicatorColor;
            float fill = (float)lit / segments;
            charges.SetProgress(fill, fill);
        }
    }
}
