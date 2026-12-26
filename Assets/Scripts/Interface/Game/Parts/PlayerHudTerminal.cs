using Arcatech.Items;
using Arcatech.Lewding;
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
        [System.Serializable]
        private struct MeterLayout
        {
            public float top;
            [Min(5f)] public float height;
            [Range(1, 64)] public int segments;
            [Min(1f)] public float labelSize;
            [Min(1f)] public float digitSize;

            public MeterLayout(float top, float height, int segments, float labelSize, float digitSize)
            {
                this.top = top;
                this.height = height;
                this.segments = segments;
                this.labelSize = labelSize;
                this.digitSize = digitSize;
            }
        }

        [Header("Terminal frame")]
        [SerializeField] private Vector2 terminalSize = new(488f, 184f);
        [SerializeField, Min(0f)] private float frameCornerCut = 17f;
        [SerializeField, Range(0f, 1f)] private float backdropOpacity = 0.775f;
        [SerializeField] private Color displaySurface = new Color32(15, 20, 31, 255);
        [SerializeField] private Color displayEdge = new Color32(61, 75, 96, 255);
        [SerializeField] private Color unlitDigits = new Color32(47, 55, 69, 255);
        [SerializeField, Min(0f)] private float displayBorder = 1f;
        [SerializeField] private Rect dividerRect = new(12, 101, 464, 1);
        [SerializeField] private Color dividerColor = new Color32(113, 135, 167, 110);

        [Header("Portrait")]
        [SerializeField, Min(12f)] private float portraitWidth = 184f;
        [SerializeField, Min(0f)] private float portraitGap = 6f;
        [SerializeField, Min(0f)] private float portraitInset = 6f;

        [Header("Resource meters")]
        [SerializeField] private MeterLayout healthLayout = new(12, 23, 20, 17, 23);
        [SerializeField] private MeterLayout energyLayout = new(46, 23, 20, 17, 23);
        [SerializeField] private MeterLayout heatLayout = new(81, 12, 32, 11, 12);
        [SerializeField, Tooltip("X position and width")] private Vector2 meterLabel = new(100, 49);
        [SerializeField, Tooltip("X position and width")] private Vector2 meterTrack = new(148, 266);
        [SerializeField, Tooltip("X position and width")] private Vector2 meterDisplay = new(419, 57);
        [SerializeField] private Vector2 meterFillInset = new(3, 2);

        [Header("Armor")]
        [SerializeField] private StatBarContainerUIScript armorRingPrefab;
        [SerializeField] private Sprite armorShieldIcon;
        [SerializeField] private Rect armorBezelRect = new(13, 9, 76, 76);
        [SerializeField] private Rect armorBackgroundRect = new(14, 10, 74, 74);
        [SerializeField] private Rect armorRingRect = new(16, 12, 70, 70);
        [SerializeField] private Rect armorIconRect = new(34, 28, 34, 34);
        [SerializeField] private Rect armorLabelRect = new(9, 82, 84, 14);
        [SerializeField, Min(1f)] private float armorLabelSize = 11f;

        [Header("Ability slots")]
        [SerializeField] private Rect firstActionSlot = new(14, 106, 73, 72);
        [SerializeField, Min(0f)] private float actionSlotGap = 4f;
        [SerializeField, Min(1f)] private float emptySlotLabelSize = 17f;

        [Header("Overcharge")]
        [SerializeField] private Rect scopeRect = new(328, 106, 148, 72);
        [SerializeField] private Rect scopeWaveformRect = new(335, 131, 84, 35);
        [SerializeField] private Rect scopeLabelRect = new(335, 113, 136, 16);
        [SerializeField] private Rect scopeNumberRect = new(419, 132, 49, 33);
        [SerializeField, Min(1f)] private float scopeLabelSize = 12f;
        [SerializeField, Min(1f)] private float scopeNumberSize = 20f;

        [Header("Corruption interference")]
        [SerializeField, Min(0.05f)] private float corruptionScopePulseDuration = 0.5f;
        [SerializeField, Range(0f, 1f)] private float maximumStageNoise = 0.16f;
        [SerializeField, Range(0f, 1f)] private float resonanceScreenIntensity = 0.225f;
        [SerializeField, Min(0.05f)] private float resonanceScreenDuration = 0.28f;

        private float TerminalOffset => portraitWidth + portraitGap;
        internal Vector2 TerminalSize => terminalSize;
        internal Rect ActionSlotRect(int index) => new(firstActionSlot.x + index * (firstActionSlot.width + actionSlotGap),
            firstActionSlot.y, firstActionSlot.width, firstActionSlot.height);
        private readonly System.Collections.Generic.List<TextMeshProUGUI> digitGhosts = new();

        private UITheme theme;
        private readonly ArcatechPalette fallback = new();
        private ArcatechPalette Palette => theme ? theme.Palette : fallback;
        private StatBarContainerUIScript health, energy, heat, armor;
        private TextMeshProUGUI healthNumber, healthLabel, energyNumber, energyLabel, heatNumber, heatLabel, armorLabel, scopeLabel, scopeNumber;
        private Image armorIcon;
        private Graphic[] heatWidgets;
        private TerminalShellGraphic surface, portraitSurface;
        private PlayerHudPortrait portrait;
        private TerminalScopeGraphic scope;
        private TextMeshProUGUI scopeGhost;
        private SuitDamageComponent suit;
        private WeaponHeatComponent weaponHeat;
        private TailsOverchargeModule overcharge;
        private CorruptionComponent corruption;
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
        private float corruptionPulseUntil, corruptionPulseStrength;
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

            ((RectTransform)transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, TerminalOffset + terminalSize.x);
            ((RectTransform)transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, terminalSize.y);
            BuildPortrait();
            surface = Widget<TerminalShellGraphic>("Terminal", 0, 0, terminalSize.x, terminalSize.y);
            surface.SetCornerCut(frameCornerCut);
            surface.raycastTarget = false;
            surface.transform.SetAsFirstSibling();
            Panel("Divider", dividerRect, dividerColor);

            health = Meter("HP", healthLayout, out healthLabel, out healthNumber, out _);
            energy = Meter("EN", energyLayout, out energyLabel, out energyNumber, out _);
            heat = Meter("HEAT", heatLayout, out heatLabel, out heatNumber, out heatWidgets, showTrail: false);
            health.SetColors(new ColorSet { ThemeRole = UIColorRole.AlertRed, BaseColor = fallback.AlertRed });
            ApplyEnergyStyle();

            if (armorRingPrefab)
            {
                var bezel = Widget<ResourceBarGraphic>("Armor bezel", armorBezelRect);
                bezel.Configure(ResourceBarGraphic.Shape.Ring, 1, 1f);
                bezel.color = displayEdge;
                bezel.raycastTarget = false;
                bezel.SetProgress(1f, 1f);
                var backing = Widget<ResourceBarGraphic>("Armor background", armorBackgroundRect);
                backing.Configure(ResourceBarGraphic.Shape.Ring, 1, 1f);
                backing.color = displaySurface;
                backing.raycastTarget = false;
                backing.SetProgress(1f, 1f);
                armor = Instantiate(armorRingPrefab, transform);
                Place((RectTransform)armor.transform, TerminalOffset + armorRingRect.x, armorRingRect.y,
                    armorRingRect.width, armorRingRect.height);
                armor.SetMarker(0.5f);
            }
            armorIcon = Panel("Armor / Plugin icon", armorIconRect, Color.white);
            armorIcon.preserveAspect = true;
            SetPluginIcon(null);
            armorLabel = Label("Armor status", "ARM", armorLabelRect, armorLabelSize, TextAlignmentOptions.Center);
            for (int i = 0; i < UIReferences.ShownUsableTypes.Count; i++)
            {
                Rect slot = ActionSlotRect(i);
                FramedPanel("Action slot", slot);
                Label("Empty slot", "—", slot, emptySlotLabelSize, TextAlignmentOptions.Center);
            }
            actions.UseTerminalLayout(this);
            Place((RectTransform)actions.transform, TerminalOffset, 0, terminalSize.x, terminalSize.y);
            actions.transform.SetAsLastSibling();

            FramedPanel("Oscilloscope", scopeRect);
            scope = Widget<TerminalScopeGraphic>("Waveform", scopeWaveformRect);
            scope.raycastTarget = false;
            scopeLabel = Label("Overcharge state", "OC", scopeLabelRect, scopeLabelSize);
            scopeGhost = GhostDigits("Overcharge", scopeNumberRect, scopeNumberSize);
            scopeNumber = Label("Overcharge value", "", scopeNumberRect, scopeNumberSize, TextAlignmentOptions.Right);
            effectsRow = new TerminalEffectsRow(surface.rectTransform);
            RefreshTheme();
            RenderArmor(0, 0);
            RenderHeat();
        }

        private void BuildPortrait()
        {
            portraitSurface = Widget<TerminalShellGraphic>("Portrait monitor", -TerminalOffset, 0, portraitWidth, terminalSize.y);
            portraitSurface.SetCornerCut(frameCornerCut);
            portraitSurface.raycastTarget = false;
            var maskObject = new GameObject("Portrait screen", typeof(RectTransform), typeof(CanvasRenderer));
            maskObject.layer = gameObject.layer;
            var maskRect = (RectTransform)maskObject.transform;
            maskRect.SetParent(portraitSurface.transform, false);
            float screenWidth = Mathf.Max(1f, portraitWidth - 2f * portraitInset);
            float screenHeight = Mathf.Max(1f, terminalSize.y - 2f * portraitInset);
            Place(maskRect, portraitInset, portraitInset, screenWidth, screenHeight);
            var maskGraphic = maskObject.AddComponent<TerminalShellGraphic>();
            maskGraphic.SetCornerCut(frameCornerCut);
            maskGraphic.raycastTarget = false;
            maskGraphic.color = Color.white;
            maskObject.AddComponent<Mask>().showMaskGraphic = false;
            var imageObject = new GameObject("Live portrait", typeof(RectTransform), typeof(CanvasRenderer));
            imageObject.layer = gameObject.layer;
            var imageRect = (RectTransform)imageObject.transform;
            imageRect.SetParent(maskRect, false);
            Place(imageRect, 0, 0, screenWidth, screenHeight);
            var image = imageObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.enabled = false;
            portrait = portraitSurface.gameObject.AddComponent<PlayerHudPortrait>();
            portrait.Initialize(image);
        }

        private StatBarContainerUIScript Meter(string title, MeterLayout layout,
            out TextMeshProUGUI caption, out TextMeshProUGUI readout, out Graphic[] widgets, bool showTrail = true)
        {
            float y = layout.top, height = layout.height;
            caption = Label(title + " label", title, new Rect(meterLabel.x, y, meterLabel.y, height), layout.labelSize);
            var track = FramedPanel(title + " track", new Rect(meterTrack.x, y, meterTrack.y, height));
            var fill = Widget<ResourceBarGraphic>(title + " fill", meterTrack.x + meterFillInset.x, y + meterFillInset.y,
                meterTrack.y - 2f * meterFillInset.x, height - 2f * meterFillInset.y);
            fill.raycastTarget = false;
            fill.Configure(ResourceBarGraphic.Shape.Segmented, layout.segments);
            var display = FramedPanel(title + " display", new Rect(meterDisplay.x, y - 1, meterDisplay.y, height + 2));
            var digits = new Rect(meterDisplay.x + 2, y - 2, meterDisplay.y - 6, height + 4);
            var ghost = GhostDigits(title, digits, layout.digitSize);
            readout = Label(title + " value", "0", digits, layout.digitSize,
                TextAlignmentOptions.Right);
            var meter = fill.gameObject.AddComponent<StatBarContainerUIScript>();
            meter.ConfigureGraphic(fill, readout, showTrail: showTrail);
            widgets = new Graphic[] { caption, track, fill, display, ghost, readout };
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
            portrait?.Bind(player);
            suit = player.GetComponent<SuitDamageComponent>();
            weaponHeat = WeaponHeatComponent.Find(player.transform);
            overcharge = player.GetComponent<TailsOverchargeModule>();
            corruption = player.GetComponent<CorruptionComponent>();
            inputs = player.GetComponent<UnitInputsComponent>();
            effectsController = player.GetComponent<EntityEffectController>();
            if (suit)
            {
                suit.HealthChanged += RenderArmor;
                suit.DamageTaken += OnArmorDamage;
            }
            if (weaponHeat) weaponHeat.Changed += RenderHeat;
            if (overcharge)
            {
                overcharge.OnUIUpdate += ReadOvercharge;
                ReadOvercharge(overcharge.CurrentUISnapshot);
            }
            if (corruption) corruption.OnCorruptionDelta += OnCorruptionDelta;
            if (inputs) inputs.EnergyRejected += WarnEnergy;
            lastArmor = lastArmorMax = lastHeat = lastHeatMax = 0f;
            RenderArmor(suit ? suit.Health : 0, suit ? suit.MaxHealth : 0);
            RenderHeat();
            RenderEffects();
        }

        private void Unbind()
        {
            if (portrait) portrait.Bind(null);
            if (suit)
            {
                suit.HealthChanged -= RenderArmor;
                suit.DamageTaken -= OnArmorDamage;
            }
            if (weaponHeat) weaponHeat.Changed -= RenderHeat;
            if (overcharge) overcharge.OnUIUpdate -= ReadOvercharge;
            if (corruption) corruption.OnCorruptionDelta -= OnCorruptionDelta;
            if (inputs) inputs.EnergyRejected -= WarnEnergy;
            suit = null;
            weaponHeat = null;
            overcharge = null;
            corruption = null;
            corruptionPulseUntil = corruptionPulseStrength = 0f;
            inputs = null;
            effectsController = null;
        }

        private void OnArmorDamage(int damage, int max) => ShowPortraitDamage(damage, max);

        private void OnCorruptionDelta(float current, float delta, CorruptionChangeSource source)
        {
            if (delta <= 0f || source is CorruptionChangeSource.Restore or CorruptionChangeSource.Manual) return;

            if (source == CorruptionChangeSource.CrystalResonance)
            {
                var glitch = ArcaTech.UI.GlitchController.Instance;
                if (glitch)
                    glitch.TriggerResonanceGlitch(resonanceScreenIntensity * Mathf.Clamp(delta, 0.5f, 2f),
                        resonanceScreenDuration);
                return;
            }

            float strength = Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(delta / 15f));
            corruptionPulseStrength = Mathf.Max(CorruptionBurst(), strength);
            corruptionPulseUntil = Time.time + corruptionScopePulseDuration;
        }

        private float CorruptionBurst() => corruptionPulseStrength *
            Mathf.Clamp01((corruptionPulseUntil - Time.time) / Mathf.Max(0.05f, corruptionScopePulseDuration));

        public void ShowPortraitDamage(float damage, float max)
        {
            if (portrait && damage > 0f && max > 0f)
                portrait.TriggerInterference(damage / max);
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
            if (!available) energyNumber.text = string.Empty;
            if (delta < 0f) pulseUntil = Time.time + 0.3f;
        }

        internal void SetPluginIcon(Sprite icon)
        {
            armorIcon.sprite = icon ? icon : armorShieldIcon;
            armorIcon.enabled = armorIcon.sprite;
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
            armorIcon.color = destroyed ? new Color(1f, 0.35f, 0.45f, 0.55f) : Color.white;
            armorLabel.text = destroyed ? "ARM / BROKEN" : damaged ? "ARM / DMG" : equipped ? "ARM" : "ARM / —";
            armorLabel.color = damaged || destroyed ? Palette.AlertRed : Palette.TextSecondary;
        }

        private void RenderHeat()
        {
            var weapon = weaponHeat ? weaponHeat.Active : null;
            float max = weapon != null ? weapon.maxHeat : 0f;
            bool available = max > 0f;
            foreach (var widget in heatWidgets)
                widget.enabled = available;
            bool locked = available && weaponHeat.IsOverheated;
            float current = weapon != null ? weaponHeat.Heat : 0f;
            heatStyle.ThemeRole = !available ? UIColorRole.TextSecondary : locked ? UIColorRole.AlertRed : UIColorRole.CrystalAmber;
            heatStyle.BaseColor = !available ? fallback.TextSecondary : locked ? fallback.AlertRed : fallback.CrystalAmber;
            heat.SetColors(heatStyle);
            heat.SetMarker(available ? weapon.resumeThreshold : null);
            heat.UpdateValue(current, max, max == lastHeatMax ? current - lastHeat : 0f);
            heatLabel.text = locked ? "LOCK" : "HEAT";
            heatLabel.color = !available ? Palette.TextSecondary : locked ? Palette.AlertRed : Palette.CrystalAmber;
            int percent = available ? Mathf.RoundToInt(100f * current / max) : 0;
            if (percent > 0)
                heatNumber.SetText("{0:0}", percent);
            else
                heatNumber.text = string.Empty;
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
            if (!hasEnergy) energyNumber.text = string.Empty;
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
            float noise = corruption && corruption.Context != null
                ? maximumStageNoise * ((int)corruption.Context.Stage - 1) / 3f : 0f;
            float burst = CorruptionBurst();
            scope.enabled = available || noise > 0f || burst > 0f;
            if (!available)
            {
                scopeLabel.text = "OC / —";
                scopeNumber.text = "";
                scopeGhost.text = "888";
                if (scope.enabled)
                {
                    scope.color = Palette.ArcaCyan;
                    scope.SetSignal(Time.time * 9f, 0.06f, noise, burst, Palette.ResonanceMagenta);
                }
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
            {
                scopeGhost.text = "88.8";
                scopeNumber.SetText("{0:1}", overcharge.ActiveSecondsRemaining);
            }
            else if (snapshot.CurrentState == OverchargeModuleState.Idle)
            {
                scopeGhost.text = "888";
                scopeNumber.text = string.Empty;
            }
            else
            {
                scopeGhost.text = "888%";
                scopeNumber.SetText("{0:0}%", snapshot.CurrentState == OverchargeModuleState.InSpendWindow ? progress * 100f : 100f);
            }
            scopeNumber.color = scopeLabel.color = scope.color = active ? Palette.ResonanceMagenta : Palette.ArcaCyan;
            scope.SetSignal(Time.time * 9f, strength, noise, burst, Palette.ResonanceMagenta);
        }

        private void RefreshTheme()
        {
            if (!built || !surface) return;
            Color backdrop = Palette.PanelSurface;
            backdrop.a *= (theme ? theme.BackdropOpacity : 0.8f) * backdropOpacity;
            surface.color = backdrop;
            surface.SetAccent(Palette.TechnoBlue);
            portraitSurface.color = Palette.PanelSurface;
            portraitSurface.SetAccent(Palette.TechnoBlue);
            foreach (var label in GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (label.transform.parent != transform) continue;
                bool ghost = digitGhosts.Contains(label);
                bool numeric = ghost || label == healthNumber || label == energyNumber || label == heatNumber || label == scopeNumber;
                var role = numeric ? UIFontRole.Digits : label == scopeLabel ? UIFontRole.Heading : UIFontRole.Body;
                TMP_FontAsset font = theme ? theme.GetFont(role) : null;
                if (font) label.font = font;
                label.color = ghost ? unlitDigits : numeric ? Palette.TextPrimary : Palette.TextSecondary;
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
                terminalSize.y + (visible ? TerminalEffectsRow.Height : 0f));
        }
        private Image Panel(string title, Rect layout, Color tint)
        {
            var panel = Widget<Image>(title, layout);
            panel.color = tint;
            panel.raycastTarget = false;
            return panel;
        }

        private Image FramedPanel(string title, Rect layout)
        {
            var panel = Panel(title, layout, displaySurface);
            var outline = panel.gameObject.AddComponent<Outline>();
            outline.effectColor = displayEdge;
            outline.effectDistance = Vector2.one * displayBorder;
            return panel;
        }

        private TextMeshProUGUI GhostDigits(string title, Rect layout, float size)
        {
            var ghost = Label(title + " unlit digits", "888", layout, size, TextAlignmentOptions.Right);
            digitGhosts.Add(ghost);
            return ghost;
        }

        private TextMeshProUGUI Label(string title, string text, Rect layout, float size,
            TextAlignmentOptions alignment = TextAlignmentOptions.Left)
        {
            var label = Widget<TextMeshProUGUI>(title, layout);
            label.text = text;
            label.alignment = alignment;
            label.fontSize = size;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        private T Widget<T>(string title, Rect layout) where T : Graphic =>
            Widget<T>(title, layout.x, layout.y, layout.width, layout.height);

        private T Widget<T>(string title, float x, float y, float width, float height) where T : Graphic
        {
            var widget = new GameObject(title, typeof(RectTransform), typeof(CanvasRenderer));
            widget.layer = gameObject.layer;
            var rect = (RectTransform)widget.transform;
            rect.SetParent(transform, false);
            Place(rect, x + TerminalOffset, y, width, height);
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
