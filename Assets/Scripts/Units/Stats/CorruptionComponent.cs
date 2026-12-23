using System;
using System.Collections.Generic;
using Arcatech.Items;
using Arcatech.SaveSystem;
using Arcatech.Stats;
using Arcatech.Units;
using Arcatech.Units.Control;
using Arcatech.Usables.Effects;
using UnityEngine;
using UnityEngine.Events;

namespace Arcatech.Lewding
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EntityStatsComponent), typeof(FaceController))]
    public sealed class CorruptionComponent : MonoBehaviour, IStateAugmentor, IStatUpdatesViewer, IUnitInventoryView
    {
        [SerializeField] private CorruptionSettingsSO settings;
        [SerializeField] private bool passiveDecreaseEnabled = true;
        [SerializeField] private SkinnedMeshRenderer eyeRenderer;
        [SerializeField, ColorUsage(false, true)] private Color eyeEmission = new(3f, 0.05f, 1.5f);
        [SerializeField] private Material eyeMaterial;
        private int eyeSlot = 1;
        private MaterialPropertyBlock eyeGlow;
        private FaceController faceController;
        private StanceClipSwitcher stanceSwitcher;
        
        private StateMachineContext machineContext;
        private EntityStatsComponent stats;
        private float elapsed;
        private float resonanceElapsed;
        private float damagedArmorElapsed;
        private SuitDamageComponent suit;
        private EffectsReceiverComponent effectsReceiver;
        private ActiveEffectInstance activeFinisherBonus;
        private readonly EffectFactory effectFactory = new();
        private readonly HashSet<CrystalResonanceZone> resonanceZones = new();
        private float lastCurrent;
        private CorruptionStage lastStage;

        public CorruptionContext Context { get; private set; }
        public CorruptionPluginSO ActivePlugin { get; private set; }
        
        public float MaxReached { get; private set; }
        public float PassiveSecondsUntilTick => settings ? Mathf.Max(0f, settings.PassiveInterval - elapsed) : 0f;
        public int ActiveResonanceZones => resonanceZones.Count;
        public float ResonanceSecondsUntilTick => settings ? Mathf.Max(0f, settings.ResonanceInterval - resonanceElapsed) : 0f;
        public bool PassiveDecreaseEnabled { get => passiveDecreaseEnabled; set => passiveDecreaseEnabled = value; }
        public bool PassiveDecreaseActive => passiveDecreaseEnabled && (!ActivePlugin || !ActivePlugin.disablePassiveDecrease);
        public float EffectivePassiveDecrease => settings ? settings.PassiveDecrease + (ActivePlugin ? ActivePlugin.additionalPassiveDecrease : 0f) : 0f;
        public bool UseEnergyDonationMode => ActivePlugin && ActivePlugin.useEnergyDonationMode;
        public float DamagedArmorSecondsUntilTick => ActivePlugin ? Mathf.Max(0f, ActivePlugin.damagedArmorInterval - damagedArmorElapsed) : 0f;
        public event UnityAction<InventoryChangeType, Item, int> ViewChangedInventory;
        public event Action<float> OnCorruptionChanged;
        public event Action<float, float, CorruptionChangeSource> OnCorruptionDelta;
        public event Action<CorruptionStage> OnStageChanged;

        public void Attach(IStateAugmentorReceiver machine)
        {
            machineContext = machine.Context;
            stats = machineContext.Stats;
            if (!stats || !settings || !stats.HasStat(ResourceStatType.Corruption))
            {
                Debug.LogWarning("Corruption requires settings and a configured Corruption stat.", this);
                return;
            }

            Context = new CorruptionContext(stats, settings);
            machineContext.Corruption = Context;
            faceController = GetComponent<FaceController>();
            if (!eyeRenderer && faceController) eyeRenderer = faceController.FaceRenderer;
            if (eyeMaterial)
            {
                foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    int slot = Array.IndexOf(renderer.sharedMaterials, eyeMaterial);
                    if (slot < 0) continue;
                    eyeRenderer = renderer;
                    eyeSlot = slot;
                    break;
                }
            }
            stanceSwitcher = GetComponent<StanceClipSwitcher>();
            suit = GetComponent<SuitDamageComponent>();
            effectsReceiver = GetComponent<EffectsReceiverComponent>();
            ApplyPluginBounds();
            lastCurrent = Context.Current;
            lastStage = Context.Stage;
            MaxReached = lastCurrent;
            elapsed = 0f;
            resonanceElapsed = 0f;
            damagedArmorElapsed = 0f;
            LevelProgressController.TryGetInstance()?.RegisterCorruption(this);
            if (isActiveAndEnabled)
            {
                stats.RegisterStatsViewer(this);
                ApplyStagePresentation(Context.Stage);
            }
        }

        public void Detach(IStateAugmentorReceiver machine)
        {
            RemoveFinisherBonus();
            ResetStagePresentation();
            if (stats) stats.UnregisterStatsViewer(this);
            if (machineContext != null && machineContext.Corruption == Context) machineContext.Corruption = null;
            machineContext = null;
            Context = null;
        }

        private void OnEnable()
        {
            if (stats && Context != null)
            {
                stats.RegisterStatsViewer(this);
                ApplyStagePresentation(Context.Stage);
            }
        }

        private void OnDisable()
        {
            if (stats) stats.UnregisterStatsViewer(this);
            RemoveFinisherBonus();
            ResetStagePresentation();
        }

        private void Update()
        {
            if (Context == null || stats.Paused || machineContext.DeadState) return;

            Synchronize(Context.Current);
            TickResonance(Time.deltaTime);
            TickDamagedArmor(Time.deltaTime);
            if (!PassiveDecreaseActive)
            {
                elapsed = 0f;
                return;
            }

            elapsed += Time.deltaTime;
            while (elapsed >= settings.PassiveInterval)
            {
                elapsed -= settings.PassiveInterval;
                TryPassiveTick();
            }
        }

        public bool TryPassiveTick() => Context != null && PassiveDecreaseActive &&
            Context.PassiveTick(ActivePlugin ? ActivePlugin.additionalPassiveDecrease : 0f);

        public void RefreshView(InventoryChangeNotification notification)
        {
            if (notification.InventorySnapshot == null || notification.ChangeType is InventoryChangeType.PickUp or InventoryChangeType.Use)
                return;

            CorruptionPluginSO next = null;
            foreach (var equipment in notification.InventorySnapshot.ListEquipped)
            {
                if (equipment.Slot != ItemSlot.Plugin) continue;
                next = equipment.CorruptionPlugin;
                break;
            }

            if (next == ActivePlugin) return;
            RemoveFinisherBonus();
            ActivePlugin = next;
            damagedArmorElapsed = 0f;
            if (!PassiveDecreaseActive) elapsed = 0f;
            ApplyPluginBounds();
        }

        private void ApplyPluginBounds()
        {
            if (Context == null) return;
            Context.SetPluginBounds(ActivePlugin ? ActivePlugin.minimumCorruption : 0f,
                ActivePlugin ? ActivePlugin.maximumCorruption : 100f);
        }

        private void TickDamagedArmor(float deltaTime)
        {
            if (!ActivePlugin || ActivePlugin.damagedArmorGain <= 0f || !suit || suit.MaxHealth <= 0 ||
                suit.Stage == SuitDamageStage.Intact)
            {
                damagedArmorElapsed = 0f;
                return;
            }

            float interval = Mathf.Max(0.1f, ActivePlugin.damagedArmorInterval);
            damagedArmorElapsed += deltaTime;
            while (damagedArmorElapsed >= interval)
            {
                damagedArmorElapsed -= interval;
                Context.ChangeWithinStage(ActivePlugin.damagedArmorGain, CorruptionChangeSource.DamagedArmor);
            }
        }

        public bool ApplyFinisherBonus()
        {
            if (!ActivePlugin || !ActivePlugin.finisherBonus || !effectsReceiver || !effectsReceiver.Controller ||
                machineContext?.Owner == null) return false;

            var owner = machineContext.Owner;
            var effect = ActivePlugin.finisherBonus;
            var instance = effectFactory.Create(effect, owner);
            effectsReceiver.Controller.AddEffect(instance, owner, effectsReceiver, transform.position, transform.rotation);
            return effectsReceiver.Controller.HasEffect(effect.ID, out activeFinisherBonus);
        }

        private void RemoveFinisherBonus()
        {
            if (activeFinisherBonus != null && effectsReceiver && effectsReceiver.Controller)
                effectsReceiver.Controller.RemoveEffect(activeFinisherBonus);
            activeFinisherBonus = null;
        }

        public void RegisterResonanceZone(CrystalResonanceZone zone)
        {
            if (zone) resonanceZones.Add(zone);
        }

        public void UnregisterResonanceZone(CrystalResonanceZone zone)
        {
            resonanceZones.Remove(zone);
            if (resonanceZones.Count == 0) resonanceElapsed = 0f;
        }

        private void TickResonance(float deltaTime)
        {
            if (resonanceZones.Count == 0) return;

            resonanceElapsed += deltaTime;
            if (resonanceElapsed < settings.ResonanceInterval) return;

            resonanceZones.RemoveWhere(zone => !zone || !zone.HasActiveContact(this));
            if (resonanceZones.Count == 0)
            {
                resonanceElapsed = 0f;
                return;
            }

            while (resonanceElapsed >= settings.ResonanceInterval)
            {
                resonanceElapsed -= settings.ResonanceInterval;
                Context.ChangeWithinStage(settings.ResonanceGain, CorruptionChangeSource.CrystalResonance);
            }
        }

        public void HandleStatsUpdate(ResourceStatType stat, float current, float max, float delta,
            EntityStatsComponent.ExpendType changeType, BaseGameEntityComponent source, bool isImmediate = false)
        {
            if (stat != ResourceStatType.Corruption) return;
            var reason = Context?.ActiveChangeSource ?? (changeType == EntityStatsComponent.ExpendType.Equipment
                ? CorruptionChangeSource.Equipment : CorruptionChangeSource.Effect);
            Synchronize(current);
            if (delta != 0f) OnCorruptionDelta?.Invoke(current, delta, reason);
        }

        private void Synchronize(float current)
        {
            MaxReached = Mathf.Max(MaxReached, current);
            var stage = settings.GetStage(current);
            if (stage != lastStage)
            {
                lastStage = stage;
                if (isActiveAndEnabled) ApplyStagePresentation(stage);
                OnStageChanged?.Invoke(stage);
            }
            if (current == lastCurrent) return;
            lastCurrent = current;
            OnCorruptionChanged?.Invoke(current);
        }

        private void ApplyStagePresentation(CorruptionStage stage)
        {
            settings.TryGetIdleClip(stage, out var idleClip);
            settings.TryGetFacialExpression(stage, out var faceClip);
            if (stanceSwitcher) stanceSwitcher.SetUnarmedIdle(idleClip);
            if (faceController) faceController.SetIdleOverride(faceClip);
            SetEyeGlow(stage == CorruptionStage.Four);
        }

        private void SetEyeGlow(bool active)
        {
            if (!eyeRenderer || eyeRenderer.sharedMaterials.Length <= eyeSlot) return;
            if (active)
            {
                eyeGlow ??= new MaterialPropertyBlock();
                eyeGlow.SetColor("_BaseColor", new Color(1f, 0.04f, 0.45f));
                eyeGlow.SetColor("_EmissionColor", eyeEmission);
            }
            if (eyeGlow != null) eyeRenderer.SetPropertyBlock(active ? eyeGlow : null, eyeSlot);
        }

        private void ResetStagePresentation()
        {
            if (stanceSwitcher) stanceSwitcher.SetUnarmedIdle(null);
            if (faceController) faceController.SetIdleOverride(null);
            SetEyeGlow(false);
        }

        public void SetShieldValue(ResourceStatType shieldStat, float currentValue) { }

        public CorruptionProgressData CaptureProgress()
        {
            return new CorruptionProgressData
            {
                current = Context.Current,
                minimum = Context.BaseMinimum,
                maximum = Context.BaseMaximum,
                maxReached = Mathf.Max(MaxReached, Context.Current),
                passiveElapsed = elapsed
            };
        }

        public bool RestoreProgress(CorruptionProgressData progress)
        {
            if (Context == null) return false;

            float maximum = FiniteOrDefault(progress.maximum, 100f);
            maximum = maximum > 0f ? Mathf.Min(maximum, 100f) : 100f;
            float minimum = Mathf.Clamp(FiniteOrDefault(progress.minimum, 0f), 0f, maximum);
            float current = Mathf.Clamp(FiniteOrDefault(progress.current, minimum), minimum, maximum);
            if (!Context.Restore(current, minimum, maximum)) return false;

            MaxReached = Mathf.Clamp(FiniteOrDefault(progress.maxReached, Context.Current), Context.Current, 100f);
            elapsed = Mathf.Clamp(FiniteOrDefault(progress.passiveElapsed, 0f), 0f, settings.PassiveInterval);
            Synchronize(Context.Current);
            return true;
        }

        private static float FiniteOrDefault(float value, float fallback) =>
            float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;

        public void OnStateEntered(UnitState state, StateMachineContext context) { }
        public void OnStateExited(UnitState state, StateMachineContext context) { }
    }
}
