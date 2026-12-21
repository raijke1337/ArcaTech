using System.Collections.Generic;
using Arcatech.Stats;
using KBCore.Refs;
using SpankyBoy.JuiceUI.Free;
using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.UI
{
    [RequireComponent(typeof(PanelAnimator))]
    public class PlayerBarUsablesIconsContainerManager : ValidatedMonoBehaviour
    {
        [Header("References")]
        [SerializeField]
        private IconContainerUIScript iconPrefab;
        [SerializeField] private TerminalActionSlot terminalSlotPrefab;

        [SerializeField]
        private Transform usablesParent;
        
        [SerializeField,Child] private PanelAnimator panelAnimator;
        public PanelAnimator Animator => panelAnimator;

        private readonly Dictionary<UnitActionType, IconContainerUIScript> usablesIcons =
            new Dictionary<UnitActionType, IconContainerUIScript>();
        private readonly Dictionary<UnitActionType, TerminalActionSlot> terminalSlots = new();
        private PlayerHudTerminal terminalLayout;

        public void UseTerminalLayout(PlayerHudTerminal terminal)
        {
            terminalLayout = terminal;
            Vector2 size = terminal.TerminalSize;
            PlayerHudTerminal.Place((RectTransform)transform, 0, 0, size.x, size.y);
            PlayerHudTerminal.Place((RectTransform)usablesParent, 0, 0, size.x, size.y);
            if (TryGetComponent(out LayoutGroup outerLayout)) outerLayout.enabled = false;
            if (usablesParent.TryGetComponent(out LayoutGroup rowLayout)) rowLayout.enabled = false;
            if (usablesParent.TryGetComponent(out ContentSizeFitter fitter)) fitter.enabled = false;
            foreach (Transform child in usablesParent)
                child.gameObject.SetActive(false);
        }

        public void LoadIcons(Dictionary<UnitActionType, IUsable> usables,
            EntityStatsComponent stats = null, UnitInputsComponent inputs = null)
        {
            if (terminalLayout && terminalSlotPrefab)
            {
                LoadTerminalSlots(usables, stats, inputs);
                return;
            }

            if (usables == null)
            {
                HideAllIcons();
                return;
            }

            foreach (var loadedIcon in usablesIcons)
            {
                bool actionStillExists = usables.TryGetValue(loadedIcon.Key, out var equipped) && equipped != null;

                if (!actionStillExists && loadedIcon.Value != null)
                {
                    loadedIcon.Value.gameObject.SetActive(false);
                }
            }

            foreach (var actionType in UIReferences.ShownUsableTypes)
            {
                if (!usables.TryGetValue(actionType, out var usable) || usable == null) continue;

                IconContainerUIScript icon = GetOrCreateIcon(actionType);

                icon.gameObject.SetActive(true);

                icon.AssignIcon(usable).BindHotkey(actionType);


                icon.transform.SetAsLastSibling();
            }
        }

        private void LoadTerminalSlots(Dictionary<UnitActionType, IUsable> usables,
            EntityStatsComponent stats, UnitInputsComponent inputs)
        {
            for (int i = 0; i < UIReferences.ShownUsableTypes.Count; i++)
            {
                var action = UIReferences.ShownUsableTypes[i];
                terminalSlots.TryGetValue(action, out var slot);
                if (usables == null || !usables.TryGetValue(action, out var usable) || usable == null)
                {
                    if (slot) slot.gameObject.SetActive(false);
                    continue;
                }

                if (!slot)
                {
                    slot = Instantiate(terminalSlotPrefab, usablesParent);
                    slot.name = $"Terminal Action [{action}]";
                    Rect layout = terminalLayout.ActionSlotRect(i);
                    PlayerHudTerminal.Place((RectTransform)slot.transform,
                        layout.x, layout.y, layout.width, layout.height);
                    terminalSlots[action] = slot;
                }

                slot.gameObject.SetActive(true);
                slot.Bind(action, usable, stats, inputs);
            }
        }

        public void HandlePlayerAction(UnitActionType action, bool success)
        {
            if (usablesIcons.TryGetValue(action, out IconContainerUIScript icon) &&
                icon != null &&
                icon.gameObject.activeInHierarchy)
            {
                icon.OnUse(success);
            }
        }

        private IconContainerUIScript GetOrCreateIcon(UnitActionType actionType)
        {
            if (usablesIcons.TryGetValue(actionType, out IconContainerUIScript existingIcon) &&
                existingIcon != null)
            {
                return existingIcon;
            }

            IconContainerUIScript newIcon = Instantiate(iconPrefab, usablesParent);
            if (terminalLayout)
            {
                var rect = (RectTransform)newIcon.transform;
                Rect layout = terminalLayout.ActionSlotRect(UIReferences.ShownUsableTypes.IndexOf(actionType));
                PlayerHudTerminal.Place(rect, layout.x + 1, layout.y + 3, 96, 96);
                rect.localScale = Vector3.one * (Mathf.Min(layout.width, layout.height) / 72f * 0.67f);
            }

            newIcon.name = $"Usable Icon [{actionType}]";

            usablesIcons[actionType] = newIcon;

            return newIcon;
        }

        private void HideAllIcons()
        {
            foreach (var iconPair in usablesIcons)
            {
                if (iconPair.Value != null)
                {
                    iconPair.Value.gameObject.SetActive(false);
                }
            }
        }
    }
}
