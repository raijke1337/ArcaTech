using Arcatech.Items;
using Arcatech.Managers;
using Arcatech.Stats;
using Arcatech.Usables;
using Arcatech.Usables.Effects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.UI
{
    public sealed class PlayerHudTerminal : MonoBehaviour
    {
        [SerializeField] private StatBarContainerUIScript armorRingPrefab;

        private UITheme theme;
        private readonly ArcatechPalette fallback = new();
        private ArcatechPalette Palette => theme ? theme.Palette : fallback;
        private StatBarContainerUIScript health, energy, heat, armor;
        private TextMeshProUGUI healthNumber, healthLabel, energyNumber, energyLabel, heatNumber, heatLabel, armorLabel, scopeLabel, scopeNumber;
        private Image armorIcon;
        private TerminalShellGraphic surface;
        private TerminalScopeGraphic scope;
        private SuitDamageComponent suit;
        private WeaponHeatComponent weaponHeat;
        private TailsOverchargeModule overcharge;
        private UnitInputsComponent inputs;
        private EntityEffectController effectsController;
        private TerminalEffectsRow effectsRow;
        private float nextEffectsRefresh;
        private bool showingEffects;
        private OverchargeUISnapshot snapshot;
        private bool hasEnergy;
        private bool healthCritical;
        private float lastHeat, lastHeatMax, lastArmor, lastArmorMax;
        private float pulseUntil, rejectedUntil;
        private readonly ColorSet heatStyle = new();
        private readonly ColorSet energyStyle = new();
        private readonly ColorSet armorStyle = new();
        private bool built;

        public void Build(PlayerBarUsablesIconsContainerManager actions)
        {
            if (built) return;
            built = true;
            foreach (Transform child in transform)
                if (child != actions.transform) child.gameObject.SetActive(false);
            if (TryGetComponent(out LayoutGroup oldLayout)) oldLayout.enabled = false;

            surface = Widget<TerminalShellGraphic>("Terminal", 0, 0, 488, 184);
            surface.raycastTarget = false;
            surface.transform.SetAsFirstSibling();
            Panel("Divider", 12, 101, 464, 1, new Color32(113, 135, 167, 110));

            health = Meter("HP", 12, 23, 20, out healthLabel, out healthNumber);
            energy = Meter("EN", 46, 23, 20, out energyLabel, out energyNumber);
            heat = Meter("HEAT", 81, 12, 32, out heatLabel, out heatNumber);
            health.SetColors(new ColorSet { ThemeRole = UIColorRole.AlertRed, BaseColor = fallback.AlertRed });
            ApplyEnergyStyle();
            heat.SetFillTime(0.08f);

            if (armorRingPrefab)
            {
                armor = Instantiate(armorRingPrefab, transform);
                Place((RectTransform)armor.transform, 16, 12, 70, 70);
                armor.SetMarker(0.5f);
            }
            armorIcon = Panel("Suit icon", 34, 28, 34, 34, Color.white);
            armorIcon.preserveAspect = true;
            armorLabel = Label("Armor status", "ARM", 9, 82, 84, 14, 11, TextAlignmentOptions.Center);
            for (int i = 0; i < UIReferences.ShownUsableTypes.Count; i++)
            {
                int x = 14 + i * 77;
                Panel("Action slot", x, 111, 68, 64, new Color32(39, 48, 68, 220));
                Label("Empty slot", "—", x, 131, 68, 22, 17, TextAlignmentOptions.Center);
            }
            actions.UseTerminalLayout();
            actions.transform.SetAsLastSibling();

            Panel("Oscilloscope", 328, 110, 148, 65, new Color32(11, 16, 27, 225));
            scope = Widget<TerminalScopeGraphic>("Waveform", 335, 131, 84, 35);
            scope.raycastTarget = false;
            scopeLabel = Label("Overcharge state", "OC", 335, 113, 136, 16, 12);
            scopeNumber = Label("Overcharge value", "", 419, 132, 49, 33, 20, TextAlignmentOptions.Right);
            effectsRow = new TerminalEffectsRow(surface.rectTransform);
            RefreshTheme();
            RenderArmor(0, 0);
            RenderHeat();
        }

        private StatBarContainerUIScript Meter(string title, int y, int height, int segments,
            out TextMeshProUGUI caption, out TextMeshProUGUI readout)
        {
            caption = Label(title + " label", title, 100, y, 49, height, height > 15 ? 17 : 11);
            var fill = Widget<ResourceBarGraphic>(title + " fill", 151, y + 2, 260, height - 4);
            fill.raycastTarget = false;
            fill.Configure(ResourceBarGraphic.Shape.Segmented, segments);
            readout = Label(title + " value", "0", 417, y - 2, 55, height + 4, height > 15 ? 23 : 12,
                TextAlignmentOptions.Right);
            var meter = fill.gameObject.AddComponent<StatBarContainerUIScript>();
            meter.ConfigureGraphic(fill, readout);
            return meter;
        }

        private void OnEnable()
        {
            theme = UITheme.Default;
            if (theme) theme.Changed += RefreshTheme;
            if (built) RefreshTheme();
        }

        private void OnDisable()
        {
            if (theme) theme.Changed -= RefreshTheme;
            Unbind();
        }

        public void Bind(BaseGameEntityComponent player)
        {
            Unbind();
            suit = player.GetComponent<SuitDamageComponent>();
            weaponHeat = WeaponHeatComponent.Find(player.transform);
            overcharge = player.GetComponent<TailsOverchargeModule>();
            inputs = player.GetComponent<UnitInputsComponent>();
            effectsController = player.GetComponent<EntityEffectController>();
            if (suit) suit.HealthChanged += RenderArmor;
            if (weaponHeat) weaponHeat.Changed += RenderHeat;
            if (overcharge)
            {
                overcharge.OnUIUpdate += ReadOvercharge;
                ReadOvercharge(overcharge.CurrentUISnapshot);
            }
            if (inputs) inputs.EnergyRejected += WarnEnergy;
            lastArmor = lastArmorMax = lastHeat = lastHeatMax = 0f;
            RenderArmor(suit ? suit.Health : 0, suit ? suit.MaxHealth : 0);
            RenderHeat();
            RenderEffects();
        }

        private void Unbind()
        {
            if (suit) suit.HealthChanged -= RenderArmor;
            if (weaponHeat) weaponHeat.Changed -= RenderHeat;
            if (overcharge) overcharge.OnUIUpdate -= ReadOvercharge;
            if (inputs) inputs.EnergyRejected -= WarnEnergy;
            suit = null;
            weaponHeat = null;
            overcharge = null;
            inputs = null;
            effectsController = null;
        }

        public void SetResource(ResourceStatType stat, float current, float max, float delta)
        {
            if (stat == ResourceStatType.Health)
            {
                health.UpdateValue(current, max, delta);
                healthCritical = max > 0f && current / max <= 0.2f;
                ColorHealth();
            }
            if (stat != ResourceStatType.Energy) return;
            bool available = max > 0f;
            if (hasEnergy != available)
            {
                hasEnergy = available;
                rejectedUntil = 0f;
                ApplyEnergyStyle();
            }
            energy.UpdateValue(current, max, delta);
            if (!available) energyNumber.text = "—";
            if (delta < 0f) pulseUntil = Time.time + 0.3f;
        }

        private void RenderArmor(int current, int max)
        {
            if (!armor) return;
            bool equipped = suit && max > 0;
            bool destroyed = equipped && suit.Stage == SuitDamageStage.Destroyed;
            bool damaged = equipped && suit.Stage == SuitDamageStage.Damaged;
            armorStyle.ThemeRole = damaged || destroyed ? UIColorRole.AlertRed : UIColorRole.TechnoBlue;
            armorStyle.BaseColor = damaged || destroyed ? fallback.AlertRed : fallback.TechnoBlue;
            armor.SetColors(armorStyle);
            float normalized = 0f;
            if (equipped && !destroyed)
            {
                normalized = current <= suit.DamagedHealth
                    ? 0.5f * Mathf.InverseLerp(suit.DestroyedHealth, suit.DamagedHealth, current)
                    : 0.5f + 0.5f * Mathf.InverseLerp(suit.DamagedHealth, max, current);
            }
            armor.UpdateValue(normalized, equipped && !destroyed ? 1 : 0,
                max == lastArmorMax ? normalized - lastArmor : 0);
            lastArmor = normalized;
            lastArmorMax = max;
            armorIcon.sprite = equipped ? suit.SuitIcon : null;
            armorIcon.enabled = armorIcon.sprite != null;
            armorIcon.color = destroyed ? new Color(1f, 0.35f, 0.45f, 0.55f) : Color.white;
            armorLabel.text = destroyed ? "ARM / BROKEN" : damaged ? "ARM / DMG" : equipped ? "ARM" : "ARM / —";
            armorLabel.color = damaged || destroyed ? Palette.AlertRed : Palette.TextSecondary;
        }

        private void RenderHeat()
        {
            var weapon = weaponHeat ? weaponHeat.Active : null;
            float max = weapon != null ? weapon.maxHeat : 0f;
            bool available = max > 0f;
            bool locked = available && weaponHeat.IsOverheated;
            float current = weapon != null ? weaponHeat.Heat : 0f;
            heatStyle.ThemeRole = !available ? UIColorRole.TextSecondary : locked ? UIColorRole.AlertRed : UIColorRole.CrystalAmber;
            heatStyle.BaseColor = !available ? fallback.TextSecondary : locked ? fallback.AlertRed : fallback.CrystalAmber;
            heat.SetColors(heatStyle);
            heat.SetMarker(available ? weapon.resumeThreshold : null);
            heat.UpdateValue(current, max, max == lastHeatMax ? current - lastHeat : 0f);
            heatLabel.text = locked ? "LOCK" : "HEAT";
            heatLabel.color = !available ? Palette.TextSecondary : locked ? Palette.AlertRed : Palette.CrystalAmber;
            heatNumber.text = max > 0f ? $"{Mathf.RoundToInt(100f * current / max)}%" : "—";
            heatNumber.color = heatLabel.color;
            lastHeat = current;
            lastHeatMax = max;
        }

        private void ReadOvercharge(OverchargeUISnapshot data) => snapshot = data;
        private void WarnEnergy() => rejectedUntil = Time.unscaledTime + 0.35f;

        private void ColorHealth()
        {
            healthLabel.color = healthCritical ? Palette.AlertRed : Palette.TextSecondary;
            healthNumber.color = healthCritical ? Palette.AlertRed : Palette.TextPrimary;
        }

        private void ApplyEnergyStyle()
        {
            energyStyle.ThemeRole = hasEnergy ? UIColorRole.ArcaCyan : UIColorRole.TextSecondary;
            energyStyle.BaseColor = hasEnergy ? fallback.ArcaCyan : fallback.TextSecondary;
            energy.SetColors(energyStyle);
            energyLabel.color = hasEnergy ? Palette.ArcaCyan : Palette.TextSecondary;
            if (!hasEnergy) energyNumber.text = "—";
            ColorEnergyNumber();
        }

        private void ColorEnergyNumber()
        {
            energyNumber.color = !hasEnergy ? Palette.TextSecondary
                : Time.unscaledTime < rejectedUntil ? Palette.AlertRed : Palette.TextPrimary;
        }

        private void Update()
        {
            if (!built) return;
            if (Time.unscaledTime >= nextEffectsRefresh) RenderEffects();
            ColorEnergyNumber();
            bool available = hasEnergy && overcharge;
            scope.enabled = available;
            if (!available)
            {
                scopeLabel.text = "OC / —";
                scopeNumber.text = "";
                return;
            }

            bool active = snapshot.CurrentState == OverchargeModuleState.Active;
            float progress = snapshot.RequiredSpentEnergy > 0f
                ? Mathf.Clamp01(snapshot.WindowSpentEnergy / snapshot.RequiredSpentEnergy)
                : 0f;
            float strength = snapshot.CurrentState switch
            {
                OverchargeModuleState.Idle => 0.06f,
                OverchargeModuleState.InSpendWindow => 0.2f + 0.65f * progress,
                OverchargeModuleState.Ready => 0.8f,
                _ => 1f
            };
            strength = Mathf.Max(strength, Mathf.Clamp01((pulseUntil - Time.time) / 0.3f));
            scopeLabel.text = snapshot.CurrentState switch
            {
                OverchargeModuleState.Idle => "OC / IDLE",
                OverchargeModuleState.Ready => "OC / READY",
                OverchargeModuleState.InSpendWindow => "OC / CHG",
                OverchargeModuleState.Activation => "OC / ACT",
                _ => "OC / SEC"
            };
            if (active)
                scopeNumber.SetText("{0:1}", overcharge.ActiveSecondsRemaining);
            else if (snapshot.CurrentState == OverchargeModuleState.Idle)
                scopeNumber.text = "—";
            else
                scopeNumber.SetText("{0:0}%", snapshot.CurrentState == OverchargeModuleState.InSpendWindow ? progress * 100f : 100f);
            scopeNumber.color = scopeLabel.color = scope.color = active ? Palette.ResonanceMagenta : Palette.ArcaCyan;
            scope.SetSignal(Time.time * 9f, strength);
        }

        private void RefreshTheme()
        {
            if (!built || !surface) return;
            Color backdrop = Palette.PanelSurface;
            backdrop.a *= theme ? theme.BackdropOpacity * 0.775f : 0.62f;
            surface.color = backdrop;
            surface.SetAccent(Palette.TechnoBlue);
            foreach (var label in GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (label.transform.parent != transform) continue;
                bool numeric = label == healthNumber || label == energyNumber || label == scopeNumber;
                var role = numeric ? UIFontRole.Digits : label == scopeLabel ? UIFontRole.Heading : UIFontRole.Body;
                TMP_FontAsset font = theme ? theme.GetFont(role) : null;
                if (font) label.font = font;
                label.color = numeric ? Palette.TextPrimary : Palette.TextSecondary;
            }
            ColorHealth();
            ApplyEnergyStyle();
            RenderHeat();
            RenderArmor(suit ? suit.Health : 0, suit ? suit.MaxHealth : 0);
            RenderEffects();
        }

        private void RenderEffects()
        {
            nextEffectsRefresh = Time.unscaledTime + 0.1f;
            var font = theme ? theme.GetFont(UIFontRole.Body) : null;
            bool visible = effectsRow.Render(effectsController ? effectsController.ActiveEffects : null, Palette, font);
            if (showingEffects == visible) return;
            showingEffects = visible;
            surface.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                184f + (visible ? TerminalEffectsRow.Height : 0f));
        }
        private Image Panel(string title, float x, float y, float width, float height, Color tint)
        {
            var panel = Widget<Image>(title, x, y, width, height);
            panel.color = tint;
            panel.raycastTarget = false;
            return panel;
        }

        private TextMeshProUGUI Label(string title, string text, float x, float y, float width, float height, float size,
            TextAlignmentOptions alignment = TextAlignmentOptions.Left)
        {
            var label = Widget<TextMeshProUGUI>(title, x, y, width, height);
            label.text = text;
            label.alignment = alignment;
            label.fontSize = size;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        private T Widget<T>(string title, float x, float y, float width, float height) where T : Graphic
        {
            var widget = new GameObject(title, typeof(RectTransform), typeof(CanvasRenderer));
            widget.layer = gameObject.layer;
            var rect = (RectTransform)widget.transform;
            rect.SetParent(transform, false);
            Place(rect, x, y, width, height);
            return widget.AddComponent<T>();
        }

        internal static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
