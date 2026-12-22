using Arcatech.Managers;
using Arcatech.Rendering;
using Arcatech.UI;
using Arcatech.Units;
using UnityEngine;

namespace Arcatech.Items
{
    public sealed class EquipmentArmorGlow : MonoBehaviour, IEquipmentPart
    {
        public enum GlowColor { Cyan, Magenta }

        [SerializeField] private GlowColor color = GlowColor.Cyan;

        private static EquipmentArmorGlow active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ResetGlow()
        {
            active = null;
            Shader.SetGlobalColor(ArcaShaderIds.ArmorGlowColor, Color.clear);
        }

        public void OnEquip()
        {
            var theme = UITheme.Default;
            var palette = theme ? theme.Palette : new ArcatechPalette();
            Color tint = color == GlowColor.Magenta ? palette.ResonanceMagenta : palette.ArcaCyan;
            tint.a = 1f;
            active = this;
            Shader.SetGlobalColor(ArcaShaderIds.ArmorGlowColor, tint);
        }

        public void OnRemove()
        {
            if (active != this) return;
            ResetGlow();
        }

        private void OnDestroy() => OnRemove();
        public void TriggerState(StateMachineNotifyType notification) { }
    }
}
