using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.UI
{
    public sealed class TerminalFrame : MonoBehaviour
    {
        public enum Profile { Local, Window, HUD, Scanner, Notification }

        [SerializeField] private Profile profile;
        [SerializeField] private Image surface;
        [SerializeField] private Image border;
        [SerializeField] private Image shadow;
        [SerializeField] private TMP_Text heading;
        [SerializeField] private string title;
        [SerializeField, Range(0f, 1f)] private float opacity = 0.85f;
        [SerializeField, Range(0f, 1f)] private float shadowOpacity = 0.4f;
        [SerializeField] private bool cornerAccents = true;
        [SerializeField] private UIColorRole surfaceRole = UIColorRole.PanelSurface;

        private UITheme theme;
        private Image[] accents;

        private void OnEnable()
        {
            theme = UITheme.Default;
            if (theme) theme.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (theme) theme.Changed -= Refresh;
        }

        private void Refresh()
        {
            if (profile == Profile.Local || !theme) return;
            var palette = theme.Palette;
            var accent = profile switch
            {
                Profile.Scanner => palette.ArcaCyan,
                Profile.Notification => palette.ConfirmGreen,
                _ => palette.TechnoBlue
            };
            if (surface)
            {
                Color tint = theme.GetColor(surfaceRole, palette.PanelSurface);
                tint.a *= opacity;
                if (profile == Profile.HUD) tint.a *= theme.BackdropOpacity;
                surface.color = tint;
            }
            if (border) border.color = Color.Lerp(palette.PanelSurface, accent, 0.55f);
            if (shadow) shadow.color = new Color(0f, 0f, 0f, shadowOpacity);
            if (heading)
            {
                if (!string.IsNullOrEmpty(title)) heading.text = title;
                var font = theme.GetFont(UIFontRole.Heading);
                if (font) heading.font = font;
                heading.color = palette.TextPrimary;
            }

            if (cornerAccents && accents == null)
            {
                accents = new Image[4];
                var parent = border ? border.transform : transform;
                accents[0] = Accent(parent, Vector2.up, new Vector2(16f, 2f));
                accents[1] = Accent(parent, Vector2.up, new Vector2(2f, 16f));
                accents[2] = Accent(parent, Vector2.right, new Vector2(16f, 2f));
                accents[3] = Accent(parent, Vector2.right, new Vector2(2f, 16f));
            }
            if (accents == null) return;
            foreach (var image in accents)
            {
                image.color = accent;
                image.enabled = cornerAccents;
            }
        }

        private Image Accent(Transform parent, Vector2 corner, Vector2 size)
        {
            var item = new GameObject("Corner accent", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.layer = gameObject.layer;
            var rect = (RectTransform)item.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = corner;
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;
            var image = item.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }
    }
}
