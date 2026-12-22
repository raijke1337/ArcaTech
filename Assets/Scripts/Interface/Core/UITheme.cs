using System;
using Arcatech.Managers;
using TMPro;
using UnityEngine;

namespace Arcatech.UI
{
    public enum UIColorRole
    {
        Local = 0,
        BaseBackground = 1,
        PanelSurface = 2,
        SecondarySurface = 3,
        TextPrimary = 4,
        TextSecondary = 5,
        ArcaCyan = 6,
        TechnoBlue = 7,
        CrystalAmber = 8,
        ResonanceMagenta = 9,
        AlertRed = 10,
        ConfirmGreen = 11,
        Locked = 12,
    }

    public enum UIFontRole { Local, Heading, Body, Digits }

    [CreateAssetMenu(menuName = "ARCA/UI Theme")]
    public sealed class UITheme : ScriptableObject
    {
        [SerializeField] private ArcatechPalette palette = new();
        [SerializeField] private TMP_FontAsset heading;
        [SerializeField] private TMP_FontAsset body;
        [SerializeField] private TMP_FontAsset digits;
        [SerializeField, Range(0f, 1f)] private float backdropOpacity = 0.8f;

        private static UITheme current;
        private float? opacityOverride;

        public static UITheme Default
        {
            get
            {
                if (!current)
                    current = Resources.Load<UITheme>("Configurations/UI/DefaultUITheme");
                return current;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSettings()
        {
            if (current)
                current.opacityOverride = null;
        }

        public ArcatechPalette Palette => palette;
        public float BackdropOpacity => opacityOverride ?? backdropOpacity;
        public event Action Changed;

        // Keep the player's setting separate from the serialized asset.
        public void SetBackdropOpacity(float opacity)
        {
            opacityOverride = Mathf.Clamp01(opacity);
            Refresh();
        }

        public void Refresh() => Changed?.Invoke();

        public TMP_FontAsset GetFont(UIFontRole role) => role switch
        {
            UIFontRole.Heading => heading ? heading : body,
            UIFontRole.Body => body,
            UIFontRole.Digits => digits ? digits : body,
            _ => null
        };

        public Color GetColor(UIColorRole role, Color local) => GetColor(palette, role, local);

        public static Color GetColor(ArcatechPalette palette, UIColorRole role, Color local) => role switch
        {
            UIColorRole.BaseBackground => palette.BaseBackground,
            UIColorRole.PanelSurface => palette.PanelSurface,
            UIColorRole.SecondarySurface => palette.SecondarySurface,
            UIColorRole.TextPrimary => palette.TextPrimary,
            UIColorRole.TextSecondary => palette.TextSecondary,
            UIColorRole.ArcaCyan => palette.ArcaCyan,
            UIColorRole.TechnoBlue => palette.TechnoBlue,
            UIColorRole.CrystalAmber => palette.CrystalAmber,
            UIColorRole.ResonanceMagenta => palette.ResonanceMagenta,
            UIColorRole.AlertRed => palette.AlertRed,
            UIColorRole.ConfirmGreen => palette.ConfirmGreen,
            UIColorRole.Locked => palette.Locked,
            _ => local
        };

#if UNITY_EDITOR
        private void OnValidate()
        {
            // Graphic and TMP updates must run on the main thread.
            UnityEditor.EditorApplication.delayCall -= RefreshInPlayMode;
            UnityEditor.EditorApplication.delayCall += RefreshInPlayMode;
        }

        private void RefreshInPlayMode()
        {
            if (this && Application.isPlaying)
                Refresh();
        }
#endif
    }
}
