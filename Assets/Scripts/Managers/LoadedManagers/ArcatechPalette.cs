using UnityEngine;

namespace Arcatech.Managers
{
    [System.Serializable]
    public class ArcatechPalette
    {
        // Базовый фон — затемнение сцены, крупные фоновые области
        public Color BaseBackground = HexToColor("#10131D");

        // Поверхность панели — карточки, меню, контейнеры
        public Color PanelSurface = HexToColor("#1B2230");

        // Вторичная поверхность — внутренние блоки, неактивные ячейки
        public Color SecondarySurface = HexToColor("#273044");

        // Светлый текст — основной текст, активные подписи
        public Color TextPrimary = HexToColor("#EAF4FF");

        // Вторичный текст — описания, служебные данные
        public Color TextSecondary = HexToColor("#91A0B8");

        // Циан ARCA — интерактивные элементы, энергия, выбор
        public Color ArcaCyan = HexToColor("#29D7FF");

        // Синий техно — вторичные активные состояния, навигация
        public Color TechnoBlue = HexToColor("#447BFF");

        // Янтарный кристалл — редкие предметы, секреты, исследование
        public Color CrystalAmber = HexToColor("#FFB84A");

        // Розово-магентовый резонанс — перегрузка, риск, взрослый контент, особые состояния
        public Color ResonanceMagenta = HexToColor("#FF4FA3");

        // Красный тревоги — урон, поражение, критические предупреждения
        public Color AlertRed = HexToColor("#FF5268");

        // Зеленый подтверждения — успешное действие, доступно, завершено
        public Color ConfirmGreen = HexToColor("#5EE6A8");

        // Заблокированный — недоступные вкладки, закрытые награды
        public Color Locked = HexToColor("#566174");

        private static Color HexToColor(string hex)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color color))
                return color;

            Debug.LogError($"[ArcatechPalette] Не удалось распарсить цвет: {hex}");
            return Color.magenta;
        }
    }
}
