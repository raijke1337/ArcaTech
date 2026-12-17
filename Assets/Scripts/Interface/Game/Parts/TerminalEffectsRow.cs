using System.Collections.Generic;
using Arcatech.Managers;
using Arcatech.Usables.Effects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.UI
{
    internal sealed class TerminalEffectsRow
    {
        private const float TileWidth = 68f;
        private const float BadgeWidth = 32f;
        private const float Gap = 4f;
        public const float Height = 36f;

        private struct Entry
        {
            public ActiveEffectInstance Effect;
            public int Stacks;
            public int Order;
        }

        private sealed class Tile
        {
            public Image Frame, Background, Icon, Track, Progress;
            public TextMeshProUGUI Fallback, Count, Timer;
        }

        private readonly RectTransform root;
        private readonly Image divider;
        private readonly List<Tile> tiles = new();
        private readonly List<Entry> entries = new();
        private readonly Dictionary<string, int> groups = new();
        private readonly TextMeshProUGUI buffOverflow, debuffOverflow;

        public TerminalEffectsRow(RectTransform parent)
        {
            var container = new GameObject("Timed effects", typeof(RectTransform));
            container.layer = parent.gameObject.layer;
            root = (RectTransform)container.transform;
            root.SetParent(parent, false);
            root.anchorMin = new Vector2(0f, 1f);
            root.anchorMax = new Vector2(1f, 1f);
            root.pivot = new Vector2(0f, 1f);
            float top = -parent.rect.height;
            root.offsetMin = new Vector2(16f, top - Height);
            root.offsetMax = new Vector2(-16f, top);
            divider = Create<Image>(root, "Effects divider", 0, 0, root.rect.width, 1);
            buffOverflow = CreateBadge("Hidden buffs");
            debuffOverflow = CreateBadge("Hidden debuffs");
            root.gameObject.SetActive(false);
        }

        public bool Render(IReadOnlyList<ActiveEffectInstance> effects, ArcatechPalette palette, TMP_FontAsset font)
        {
            Collect(effects);
            float width = root.rect.width;
            if (entries.Count == 0 || width < BadgeWidth)
            {
                root.gameObject.SetActive(false);
                return false;
            }

            int hiddenBuffs = 0;
            foreach (var item in entries)
                if (!item.Effect.IsDebuff) hiddenBuffs++;
            int hiddenDebuffs = entries.Count - hiddenBuffs;
            int visible = 0;
            while (visible < entries.Count)
            {
                bool debuff = entries[visible].Effect.IsDebuff;
                int buffs = hiddenBuffs - (debuff ? 0 : 1);
                int debuffs = hiddenDebuffs - (debuff ? 1 : 0);
                if (Width(visible + 1, buffs, debuffs) > width) break;
                hiddenBuffs = buffs;
                hiddenDebuffs = debuffs;
                visible++;
            }
            if (Width(visible, hiddenBuffs, hiddenDebuffs) > width)
            {
                root.gameObject.SetActive(false);
                return false;
            }

            root.gameObject.SetActive(true);
            divider.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            divider.color = palette.TechnoBlue * new Color(1f, 1f, 1f, 0.4f);
            float x = width - Width(visible, hiddenBuffs, hiddenDebuffs);
            int used = 0;
            for (int i = 0; i < visible; i++)
                if (!entries[i].Effect.IsDebuff)
                    RenderTile(used++, entries[i], palette.ConfirmGreen, palette, font, ref x);
            RenderBadge(buffOverflow, hiddenBuffs, palette.ConfirmGreen, palette, font, ref x);
            for (int i = 0; i < visible; i++)
                if (entries[i].Effect.IsDebuff)
                    RenderTile(used++, entries[i], palette.AlertRed, palette, font, ref x);
            RenderBadge(debuffOverflow, hiddenDebuffs, palette.AlertRed, palette, font, ref x);
            for (int i = used; i < tiles.Count; i++)
                tiles[i].Frame.gameObject.SetActive(false);
            return true;
        }

        private static float Width(int tiles, int buffs, int debuffs)
        {
            int badges = (buffs > 0 ? 1 : 0) + (debuffs > 0 ? 1 : 0);
            return tiles * TileWidth + badges * BadgeWidth + Mathf.Max(0, tiles + badges - 1) * Gap;
        }

        private void Collect(IReadOnlyList<ActiveEffectInstance> effects)
        {
            entries.Clear();
            groups.Clear();
            if (effects == null) return;
            for (int i = 0; i < effects.Count; i++)
            {
                var effect = effects[i];
                if (effect.Remaining <= 0f) continue;
                if (groups.TryGetValue(effect.EffectId, out int index))
                {
                    var entry = entries[index];
                    entry.Stacks += effect.Stacks;
                    if (effect.Remaining < entry.Effect.Remaining) entry.Effect = effect;
                    entries[index] = entry;
                    continue;
                }
                groups.Add(effect.EffectId, entries.Count);
                entries.Add(new Entry { Effect = effect, Stacks = effect.Stacks, Order = i });
            }
            entries.Sort(CompareRemaining);
        }

        private static int CompareRemaining(Entry a, Entry b)
        {
            int result = a.Effect.Remaining.CompareTo(b.Effect.Remaining);
            return result == 0 ? a.Order.CompareTo(b.Order) : result;
        }

        private void RenderTile(int index, Entry item, Color accent, ArcatechPalette palette, TMP_FontAsset font, ref float x)
        {
            if (index == tiles.Count) tiles.Add(CreateTile());
            var tile = tiles[index];
            var effect = item.Effect;
            tile.Frame.gameObject.SetActive(true);
            PlayerHudTerminal.Place(tile.Frame.rectTransform, x, 5, TileWidth, 27);
            tile.Frame.color = Color.Lerp(palette.BaseBackground, accent, 0.45f);
            tile.Background.color = Color.Lerp(palette.BaseBackground, accent, 0.12f);
            tile.Icon.sprite = effect.Icon;
            tile.Icon.enabled = tile.Icon.sprite != null;
            tile.Icon.color = accent;
            tile.Fallback.gameObject.SetActive(!tile.Icon.enabled);
            StyleLabel(tile.Fallback, accent, font);
            tile.Fallback.text = effect.IsDebuff ? "−" : "+";
            tile.Count.gameObject.SetActive(item.Stacks >= 2);
            StyleLabel(tile.Count, accent, font);
            tile.Count.SetText("×{0:0}", item.Stacks);
            float remaining = effect.Remaining;
            StyleLabel(tile.Timer, remaining <= 2f ? palette.AlertRed : palette.TextPrimary, font);
            if (remaining < 10f)
                tile.Timer.SetText("{0:1}", Mathf.Ceil(remaining * 10f) / 10f);
            else
                tile.Timer.SetText("{0:0}", Mathf.Ceil(remaining));
            tile.Track.color = palette.SecondarySurface;
            tile.Progress.color = accent;
            tile.Progress.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                (TileWidth - 8f) * Mathf.Clamp01(remaining / effect.Duration));
            x += TileWidth + Gap;
        }

        private static void RenderBadge(TextMeshProUGUI badge, int count, Color accent, ArcatechPalette palette,
            TMP_FontAsset font, ref float x)
        {
            var background = (RectTransform)badge.transform.parent;
            background.gameObject.SetActive(count > 0);
            if (count == 0) return;
            PlayerHudTerminal.Place(background, x, 5, BadgeWidth, 27);
            background.GetComponent<Image>().color = Color.Lerp(palette.BaseBackground, accent, 0.3f);
            StyleLabel(badge, accent, font);
            badge.SetText("+{0:0}", count);
            x += BadgeWidth + Gap;
        }

        private Tile CreateTile()
        {
            var frame = Create<Image>(root, "Effect", 0, 5, TileWidth, 27);
            var rect = frame.rectTransform;
            var tile = new Tile
            {
                Frame = frame,
                Background = Create<Image>(rect, "Inset", 1, 1, TileWidth - 2, 25),
                Icon = Create<Image>(rect, "Icon", 4, 4, 15, 15),
                Fallback = CreateLabel(rect, "Effect sign", 4, 2, 15, 18, TextAlignmentOptions.Center),
                Count = CreateLabel(rect, "Stacks", 20, 2, 18, 18, TextAlignmentOptions.Left),
                Timer = CreateLabel(rect, "Seconds", 37, 2, 27, 18, TextAlignmentOptions.Right),
                Track = Create<Image>(rect, "Track", 4, 22, TileWidth - 8, 2),
                Progress = Create<Image>(rect, "Remaining", 4, 22, TileWidth - 8, 2)
            };
            tile.Icon.preserveAspect = true;
            return tile;
        }

        private TextMeshProUGUI CreateBadge(string name)
        {
            var background = Create<Image>(root, name, 0, 5, BadgeWidth, 27);
            return CreateLabel(background.rectTransform, "Count", 0, 0, BadgeWidth, 27, TextAlignmentOptions.Center);
        }

        private static TextMeshProUGUI CreateLabel(RectTransform parent, string name, float x, float y, float width, float height,
            TextAlignmentOptions alignment)
        {
            var text = Create<TextMeshProUGUI>(parent, name, x, y, width, height);
            text.alignment = alignment;
            text.enableAutoSizing = true;
            text.fontSizeMin = 8f;
            text.fontSizeMax = 12f;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return text;
        }

        private static void StyleLabel(TextMeshProUGUI text, Color tint, TMP_FontAsset font)
        {
            if (font && font != text.font) text.font = font;
            text.color = tint;
        }

        private static T Create<T>(RectTransform parent, string name, float x, float y, float width, float height) where T : Graphic
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            item.layer = parent.gameObject.layer;
            var rect = (RectTransform)item.transform;
            rect.SetParent(parent, false);
            PlayerHudTerminal.Place(rect, x, y, width, height);
            var graphic = item.AddComponent<T>();
            graphic.raycastTarget = false;
            return graphic;
        }
    }
}
