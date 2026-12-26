using System;
using System.Linq;
using System.Threading.Tasks;
using Arcatech.Items;
using Arcatech.Managers;
using Arcatech.Stats;
using ArcaTech.UI;
using Arcatech.Units;
using Arcatech.Units.Control;
using KBCore.Refs;
using SpankyBoy.JuiceUI.Free;
using UnityEngine;
using UnityEngine.Events;

namespace Arcatech.UI
{
    public class PlayerUnitPanel : ValidatedMonoBehaviour, IUnitInventoryView, IStatUpdatesViewer, IUnitCommandPerformer
    {
        [SerializeField, Child] protected PlayerBarUsablesIconsContainerManager usablesIcons;
       // [SerializeField, Child] protected BarsContainersManager barsManager;
       // [SerializeField, Child] protected OverchargeUIMain overcharge;
        [SerializeField] protected InventoryNotificationWindow inventoryNotification;
        [SerializeField] protected EquipmentNotificationWindow equipsNotification;
        [SerializeField,Self] PanelAnimator panelAnimator;
        [SerializeField] private PlayerHudTerminal terminal;
        [Space, SerializeField, Range(0,200)] private int bigDamageThreshold = 25;

        BaseGameEntityComponent _player;
        private EntityStatsComponent _st;
        private EntityInventoryComponent _inventory;
        private UnitInputsComponent _inputs;
        UsablesCasterComponent _usablesCasterComponent;
        TailsOverchargeModule _tailsOverchargeModule;
        public void Show() => panelAnimator.Show();
        public void Hide() => panelAnimator.Hide();
        private bool needsReload = false;

        private void Awake()
        {
            if (terminal) terminal.Build(usablesIcons);
        }

        private void OnEnable()
        {
            if (!needsReload) return;
            if (!_player)
            {
                Start();
                return;
            }
            if (terminal)
            {
                terminal.Bind(_player);
                RefreshTerminalResources();
            }
            SetupUsables();
            SetupOvercharge();
            needsReload = false;
        }

        private void Start()
        {
            DetachPlayer();
            _player = GameObject.FindWithTag("Player")?.GetComponent<BaseGameEntityComponent>();
            if (_player != null)
            {
                if (terminal) terminal.Bind(_player);
                _st = _player.GetComponent<EntityStatsComponent>();
                if (_st != null)
                {
                  //  if (!terminal) _st.RegisterStatsViewer(barsManager);
                    _st.RegisterStatsViewer(this);
                }
                else
                {
                    Debug.LogWarning("Player has no stats component, disabling");
                    panelAnimator.Hide();
                }

                _inventory = _player.GetComponent<EntityInventoryComponent>();
                if (_inventory != null)
                {
                    _inventory.SetModelView(this);
                }
                else
                {
                    Debug.LogWarning("Player has no inventory component");
                }
                _inputs = _player.GetComponent<UnitInputsComponent>();
                SetupUsables();
                SetupOvercharge();
                
                if (_inputs) _inputs.RegisterCommandHandler(this);
            }
            else
            {
                Debug.LogWarning("No player in scene but player info panel is active, disabling");
                panelAnimator.Hide();
            }

            if (inventoryNotification) inventoryNotification.Animator.Hide();
            needsReload = false;
        }

        private void OnDisable()
        {
            needsReload = true;
        }

        private void OnDestroy() => DetachPlayer();

        private void DetachPlayer()
        {
            if (_st)
            {
                //if (!terminal) _st.UnregisterStatsViewer(barsManager);
                _st.UnregisterStatsViewer(this);
            }
            if (_inputs) _inputs.UnregisterCommandHandler(this);
            if (_inventory) _inventory.RemoveModelView(this);
            _st = null;
            _inputs = null;
            _inventory = null;
        }

        private void RefreshTerminalResources()
        {
            if (!_st) return;
            foreach (var stat in new[] { ResourceStatType.Health, ResourceStatType.Energy })
                if (_st.TryGetCurrent(stat, out var current) && _st.TryGetMax(stat, out var max))
                    terminal.SetResource(stat, current, max, 0);
                else
                    terminal.SetResource(stat, 0, 0, 0);
        }

        void SetupUsables()
        {
            if (!_usablesCasterComponent) _usablesCasterComponent = _player.GetComponent<UsablesCasterComponent>();
            if (terminal)
            {
                usablesIcons.gameObject.SetActive(true);
                usablesIcons.LoadIcons(_usablesCasterComponent ? _usablesCasterComponent.GetUsables : null, _st, _inputs);
                return;
            }
    
            // if (_usablesCasterComponent != null)
            // {
            //     if (_usablesCasterComponent.GetUsables.Keys.
            //         Intersect(UIReferences.ShownUsableTypes).
            //         Any())
            //     {
            //         usablesIcons.gameObject.SetActive(true);
            //         usablesIcons.LoadIcons(_usablesCasterComponent.GetUsables);
            //         usablesIcons.Animator.Show();
            //         return;
            //     }
            // }
            //
            // // Используем условие для предотвращения повторного вызова Hide
            // if (usablesIcons.gameObject.activeSelf)
            // {
            //     usablesIcons.Animator.Hide();
            // }
        }

        void SetupOvercharge()
        {
            if (terminal) return;
            // _tailsOverchargeModule ??= _player.GetComponent<TailsOverchargeModule>();
            //
            // if (_tailsOverchargeModule != null && 
            //     barsManager.TryGetResourceBar(ResourceStatType.Energy, out var b) &&
            //     _st.TryGetMax(ResourceStatType.Energy, out var v) &&
            //     v > 0)
            // {
            //     overcharge.gameObject.SetActive(true);
            //     overcharge.SetDataSource(_tailsOverchargeModule);
            //     overcharge.Animator.Show();
            // }
            // else
            // {
            //     if (overcharge.gameObject.activeSelf)
            //     {
            //         overcharge.Animator.Hide();
            //     }
            // }
        }
        
        #region interface

        public event UnityAction<InventoryChangeType, Item, int> ViewChangedInventory;

        public void RefreshView(InventoryChangeNotification not)
        {
            if (terminal && not.ChangeType is InventoryChangeType.Initialization or InventoryChangeType.Equip or InventoryChangeType.Unequip)
            {
                var plugin = not.InventorySnapshot?.ListEquipped.FirstOrDefault(item => item.Slot == ItemSlot.Plugin);
                var description = plugin?.Description;
                terminal.SetPluginIcon(description ? description.Picture : null);
            }

            if (inventoryNotification && (not.ChangeType == InventoryChangeType.PickUp ||
                not.ChangeType == InventoryChangeType.Use))
            {
                inventoryNotification.ShowText(not);
                return;
            }

            if (equipsNotification && not.ChangeType == InventoryChangeType.Equip)
            {
                equipsNotification.gameObject.SetActive(true);
                equipsNotification.Animator.Show();
                equipsNotification.LoadItem(not.ChangedItem);
            }

            SetupUsables();
            SetupOvercharge();
        }

        public void HandleStatsUpdate(ResourceStatType stat, float statCurrent, float statMax, float statDelta, EntityStatsComponent.ExpendType changeType,
            BaseGameEntityComponent source, bool isImmediate = false)
        {
            if (terminal) terminal.SetResource(stat, statCurrent, statMax, statDelta);
            if (stat == ResourceStatType.Health && statDelta < 0)
            {
                if (terminal && changeType == EntityStatsComponent.ExpendType.ActionResult)
                    terminal.ShowPortraitDamage(-statDelta, statMax);
                if (Mathf.Abs(statDelta) > bigDamageThreshold)
                {
                    GlitchController.Instance?.TriggerGlitch(1f, -1f, playShake: isImmediate);
                }
                else
                {
                    GlitchController.Instance?.TriggerGlitch(0.2f, 0.3f, playShake: isImmediate);
                }
            }
        }

        public void SetShieldValue(ResourceStatType stat, float currentValue)
        { // NYI
        }

        #endregion

        public void PrepareCommand(UnitCommand command)
        {// noop
            }

        public void DoUnitCommand(UnitCommand command, bool wasSuccessful)
        {
            usablesIcons.HandlePlayerAction(command.Type, wasSuccessful);
        }
    }
}
