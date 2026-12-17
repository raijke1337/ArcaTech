using System.Collections.Generic;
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

        [SerializeField]
        private Transform usablesParent;
        
        [SerializeField,Child] private PanelAnimator panelAnimator;
        public PanelAnimator Animator => panelAnimator;

        private readonly Dictionary<UnitActionType, IconContainerUIScript> usablesIcons =
            new Dictionary<UnitActionType, IconContainerUIScript>();
        private bool terminalLayout;

        public void UseTerminalLayout()
        {
            terminalLayout = true;
            PlayerHudTerminal.Place((RectTransform)transform, 0, 0, 488, 184);
            PlayerHudTerminal.Place((RectTransform)usablesParent, 0, 0, 488, 184);
            if (TryGetComponent(out LayoutGroup outerLayout)) outerLayout.enabled = false;
            if (usablesParent.TryGetComponent(out LayoutGroup rowLayout)) rowLayout.enabled = false;
            if (usablesParent.TryGetComponent(out ContentSizeFitter fitter)) fitter.enabled = false;
            foreach (Transform child in usablesParent)
                child.gameObject.SetActive(false);
        }

        public void LoadIcons(Dictionary<UnitActionType, IUsable> usables)
        {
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
                PlayerHudTerminal.Place(rect, 15 + UIReferences.ShownUsableTypes.IndexOf(actionType) * 77, 109, 96, 96);
                rect.localScale = Vector3.one * 0.67f;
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
