#if MELONLOADER
using Il2Cpp;
using Il2CppTMPro;
#else
using TMPro;
#endif
using UnityEngine;
using UnityEngine.UI;
using static Bonkipelago.UI.SettingsDialog;

namespace Bonkipelago.UI
{
    internal sealed class UnlockGoalGrid
    {
        const int TileSize = 116;
        const int Spacing = 8;
        const int Step = TileSize + Spacing;
        const int MaxColumns = 7;

        readonly int _columns;
        readonly (RawImage Portrait, RawImage Padlock, TMP_Text Name)[] _tiles;

        internal int Count => _tiles.Length;
        internal Vector2 Size { get; }

        internal UnlockGoalGrid(int count)
        {
            _tiles = new (RawImage, RawImage, TMP_Text)[count];
            var rows = (count + MaxColumns - 1) / MaxColumns;
            _columns = (count + rows - 1) / rows;
            Size = new Vector2(Math.Max(480, _columns * Step - Spacing + 40), rows * Step - Spacing + 110);
        }

        internal void Create(RectTransform body, QuickQuestContainer template)
        {
            var padlock = UnavailableOverlay.TryGetMapLockTexture() ?? QuestIcons.CachedIcon("Lock");
            var border = template.transform.Find("Image").GetComponent<Image>();
            for (int i = 0; i < Count; i++)
            {
                var column = i % _columns;
                var rowWidth = Math.Min(_columns, Count - i + column) * Step - Spacing;
                var tile = Place(body, "Character", 0.5f, 0.5f, 20 + i / _columns * Step, TileSize);
                tile.sizeDelta = new Vector2(TileSize, TileSize);
                tile.anchoredPosition += new Vector2(column * Step + (TileSize - rowWidth) / 2f, 0);
                var background = tile.gameObject.AddComponent<RawImage>();
                background.color = new Color32(27, 30, 30, 255);
                background.raycastTarget = false;
                UnityEngine.Object.Instantiate(border, tile, false).raycastTarget = false;

                var portrait = Place(tile, "Portrait", 0.5f, 0.5f, 7, 80).gameObject.AddComponent<RawImage>();
                portrait.rectTransform.sizeDelta = new Vector2(80, 80);
                portrait.raycastTarget = false;

                var icon = Place(tile, "Lock", 1, 1, 55, 32).gameObject.AddComponent<RawImage>();
                icon.rectTransform.sizeDelta = new Vector2(32, 32);
                icon.rectTransform.anchoredPosition += new Vector2(-22, 0);
                icon.texture = padlock;
                icon.raycastTarget = false;

                var name = Label(tile, "Name", "", 0.05f, 0.95f, 86, 24, 21, Color.white);
                name.font = template.t_name.font;
                name.fontSharedMaterial = template.t_name.fontSharedMaterial;
                name.alignment = TextAlignmentOptions.Center;
                name.enableAutoSizing = true;
                name.fontSizeMin = 14;
                name.fontSizeMax = 21;
                _tiles[i] = (portrait, icon, name);
            }
        }

        internal void Refresh(Goals.Target[] targets)
        {
            for (int i = 0; i < Count; i++)
            {
                var target = targets[i];
                var (portrait, padlock, name) = _tiles[i];
                var character = Enum.TryParse<ECharacter>(target.Subject, out var id)
                    ? Data.CharacterData.GetValueOrDefault(id) : null;
                name.text = character?.GetName() ?? target.Subject;
                name.color = target.Complete ? Color.yellow : new Color32(206, 206, 206, 255);
                portrait.texture = character?.icon ?? QuestIcons.CachedIcon("CageKey");
                portrait.color = target.Complete ? Color.white : new Color32(80, 80, 80, 255);
                padlock.gameObject.SetActive(!target.Complete);
            }
        }
    }
}
