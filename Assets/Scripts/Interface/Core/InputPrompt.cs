using Arcatech.Units.Control;
using TMPro;
using UnityEngine;

namespace Arcatech.UI
{
    [DisallowMultipleComponent, RequireComponent(typeof(TextMeshProUGUI))]
    public sealed class InputPrompt : MonoBehaviour
    {
        [SerializeField] private string actionPath;
        [SerializeField] private bool preferGlyphs = true;
        [SerializeField] private InputGlyphSet glyphs;
        [SerializeField] private string fallback = "—";

        private TextMeshProUGUI label;

        public void Bind(string path)
        {
            actionPath = path;
            if (isActiveAndEnabled) Refresh();
        }

        private void OnEnable()
        {
            label = GetComponent<TextMeshProUGUI>();
            PlayerInputGateway.PromptsChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            PlayerInputGateway.PromptsChanged -= Refresh;
        }

        private void Refresh()
        {
            var icons = preferGlyphs ? glyphs : null;
            if (icons) label.spriteAsset = icons.SpriteAsset;
            label.text = InputPromptFormatter.GetPrompt(actionPath, icons, fallback);
        }
    }
}
