using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.UI
{
    [DisallowMultipleComponent]
    public sealed class UIThemeElement : MonoBehaviour
    {
        [SerializeField] private UIColorRole colorRole;
        [SerializeField] private UIFontRole fontRole;
        [SerializeField, Range(0f, 1f)] private float localAlpha = 1f;
        [SerializeField] private bool backdrop;

        private Graphic target;
        private UITheme theme;
        private Color localColor;
        private TMP_FontAsset localFont;

        private void Awake()
        {
            target = GetComponent<Graphic>();
            if (!target) return;

            localColor = target.color;
            if (target is TMP_Text text)
                localFont = text.font;
        }

        private void OnEnable()
        {
            if (!target) return;
            theme = UITheme.Default;
            if (!theme) return;

            theme.Changed += Apply;
            Apply();
        }

        private void OnDisable()
        {
            if (theme)
                theme.Changed -= Apply;
        }

        private void Apply()
        {
            if (colorRole != UIColorRole.Local || backdrop)
            {
                Color color = theme.GetColor(colorRole, localColor);
                color.a *= localAlpha;
                if (backdrop)
                    color.a *= theme.BackdropOpacity;
                target.color = color;
            }

            if (fontRole != UIFontRole.Local && target is TMP_Text text)
            {
                TMP_FontAsset font = theme.GetFont(fontRole);
                text.font = font ? font : localFont;
            }
        }
    }
}
