#if MELONLOADER
using Il2Cpp;
#endif
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal static class ChestUpgrade
    {
        const string RowName = "ChestUpgrade";
        const string Title = "Archipelago Chest";
        static RenderTexture _preview;
        static readonly Color HintColor = new(1f, 0.2f, 1f, 0.8f);

        public static bool IsUpgrade(ShopContainer row)
        {
            return row != null && row.name == RowName;
        }

        public static void RefreshOpen()
        {
            if (!MenuVisibility.IsShopVisible()) return;
            var windows = Cache.FindAllObjects<ShopWindow>();
            for (int i = 0; i < windows.Length; i++)
            {
                var window = windows[i];
                if (window == null || !window.gameObject.activeInHierarchy || window.shopContainers == null)
                    continue;
                Sync(window);
                if (IsUpgrade(window.currentContainer))
                    Show(window, window.currentContainer);
            }
        }

        public static void Sync(ShopWindow window)
        {
            var content = ListContent(window);
            if (content == null)
                return;

            var row = Find(content);
            if (ArchipelagoChests.Steps < 1)
            {
                if (row != null)
                {
                    UnityEngine.Object.DestroyImmediate(row.gameObject);
                    LayoutRebuilder.ForceRebuildLayoutImmediate(content.GetComponent<RectTransform>());
                }
                return;
            }

            var changed = false;
            if (row == null)
            {
                row = Create(window, content);
                changed = row != null;
            }
            if (row == null)
                return;
            if (!row.gameObject.activeSelf)
            {
                row.gameObject.SetActive(true);
                changed = true;
            }
            Paint(row);
            PlaceBeforeOffers(content, row);
            if (changed)
                LayoutRebuilder.ForceRebuildLayoutImmediate(content.GetComponent<RectTransform>());
        }

        public static void Show(ShopWindow window, ShopContainer row)
        {
            window.currentContainer = row;
            ApplyIcon(row);
            var footer = window.shopFooter;
            var name = Cache.FindChild(footer.transform, "Footer/Content/NameAndDesc/T_Name");
            if (name != null)
                Utils.SetTextAndDisableLocalization(name, Title);
            var description = Description();
            var hinted = HintCache.HasHint(ArchipelagoChests.UpgradeItem);
            if (hinted)
                description += "\n" + HintCache.GetHintText(ArchipelagoChests.UpgradeItem);
            Utils.SetTextAndDisableLocalization(footer.t_description.transform, description);
            CopyIcon(row, footer.shopContainer);
            if (footer.shopContainer != null && footer.shopContainer.levelsParent != null)
                footer.shopContainer.levelsParent.gameObject.SetActive(false);
            Paint(row);

            var finished = Filled() >= Shown(row);
            footer.buy.SetActive(!finished);
            if (finished)
                return;

            var button = window.btnBuy;
            button.gameObject.SetActive(!hinted);
            window.t_buy.gameObject.SetActive(!hinted);
            if (hinted)
                return;

            button.SetInteractable(true);
            Utils.SetCustomButton(button.gameObject, "Hint", "Hint", HintColor, () =>
            {
                var currentPoints = Network.session?.RoomState.HintPoints ?? 0;
                var currentCost = RoomRules.HintCost;
                if (currentCost > 0 && currentPoints < currentCost)
                {
                    Utils.ShowPopup("Not enough points", button.transform.position);
                    return;
                }
                Network.SendChat($"!hint {ArchipelagoChests.UpgradeItem}");
            });
            var points = Network.session?.RoomState.HintPoints ?? 0;
            var cost = RoomRules.HintCost;
            Utils.SetTextAndDisableLocalization(window.t_buy.transform, $"{points}/{cost} pts");
        }

        static ShopContainer Create(ShopWindow window, Transform content)
        {
            var template = Template(window);
            if (template == null)
                return null;
            var row = UnityEngine.Object.Instantiate(template.gameObject, content).GetComponent<ShopContainer>();
            Cache.InvalidateObjects<ShopContainer>();
            row.name = RowName;
            row.data = null;
            ApplyIcon(row);
            SetNamed(row.transform, "Alert", false);
            SetNamed(row.transform, "ActivationToggle", false);
            SetNamed(row.transform, "BackgroundLocked", false);
            SetNamed(row.transform, "I_Hint", false);
            SetNamed(row.transform, "BackgroundUnlocked", true);

            var button = row.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener((UnityAction)(() =>
            {
                var normal = row.GetComponent<MyButtonNormal>();
                if (normal != null)
                    normal.PlaySfx();
                ShopTab.Refresh(window, row);
            }));
            return row;
        }

        static ShopContainer Template(ShopWindow window)
        {
            var rows = window.shopContainers;
            ShopContainer best = null;
            var bestCount = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                if (row == null || row.levelsParent == null || IsUpgrade(row) || ShopOffers.IsOffer(row))
                    continue;
                var count = row.levelsParent.childCount;
                if (count <= bestCount)
                    continue;
                best = row;
                bestCount = count;
            }
            return best;
        }

        static Transform ListContent(ShopWindow window)
        {
            var rows = window.shopContainers;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i] != null && rows[i].transform.parent != null)
                    return rows[i].transform.parent;
            }
            return null;
        }

        static ShopContainer Find(Transform content)
        {
            for (int i = 0; i < content.childCount; i++)
            {
                var child = content.GetChild(i);
                if (child.name == RowName)
                    return child.GetComponent<ShopContainer>();
            }
            return null;
        }

        static void ApplyIcon(ShopContainer row)
        {
            var icon = Cache.FindChild(row.transform, "Icon")?.GetComponent<RawImage>();
            if (icon == null)
                return;
            if (_preview != null && !_preview.IsCreated())
            {
                UnityEngine.Object.Destroy(_preview);
                _preview = null;
            }
            if (_preview == null)
                _preview = UnlockPreviews.RenderArchipelagoChest();
            icon.texture = _preview != null ? _preview : QuestIcons.ObjectiveIcon("open_chest");
            icon.color = Color.white;
        }

        static void PlaceBeforeOffers(Transform content, ShopContainer row)
        {
            var firstOffer = content.childCount;
            for (int i = 0; i < content.childCount; i++)
            {
                if (!content.GetChild(i).name.StartsWith("ShopOffer "))
                    continue;
                firstOffer = i;
                break;
            }
            if (row.transform.GetSiblingIndex() <= firstOffer)
                return;
            row.transform.SetSiblingIndex(firstOffer);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content.GetComponent<RectTransform>());
        }

        static void Paint(ShopContainer row)
        {
            ApplyIcon(row);
            if (row.levelsParent == null || row.levelsParent.childCount == 0)
                return;
            var parent = row.levelsParent;
            var squares = Shown(row);
            var filled = Filled();
            if (filled > squares)
                filled = squares;
            parent.gameObject.SetActive(squares > 0);
            for (int i = 0; i < parent.childCount; i++)
            {
                var square = parent.GetChild(i);
                var show = i < squares;
                square.gameObject.SetActive(show);
                if (show && square.childCount > 0)
                    square.GetChild(0).gameObject.SetActive(i < filled);
            }
            PaintHint(row, filled < squares);
        }

        static int Shown(ShopContainer row)
        {
            var steps = ArchipelagoChests.Steps;
            if (row.levelsParent != null && steps > row.levelsParent.childCount)
                steps = row.levelsParent.childCount;
            return steps;
        }

        static int Filled()
        {
            var filled = ArchipelagoChests.Received();
            if (filled > ArchipelagoChests.Steps)
                filled = ArchipelagoChests.Steps;
            return filled;
        }

        static void PaintHint(ShopContainer row, bool room)
        {
            var hintIcon = Cache.GetChildWithoutError(row.gameObject, "I_Hint");
            if (hintIcon == null && row.alert != null)
            {
                hintIcon = Cache.CacheGameObject(UnityEngine.Object.Instantiate(row.alert, row.transform));
                hintIcon.name = "I_Hint";
                UnityEngine.Object.Destroy(Cache.GetComponent<AlertIcon>(hintIcon));
                var animateUi = hintIcon.AddComponent<AnimateUi>();
                animateUi.enabled = true;
                var rawImage = Cache.GetComponent<RawImage>(hintIcon);
                rawImage.texture = Items.LogoSmallOutlineColorTexture;
                rawImage.color = Color.white;
                rawImage.rectTransform.sizeDelta = new Vector2(45, 45);
            }
            if (hintIcon == null)
                return;
            hintIcon.transform.SetAsLastSibling();
            hintIcon.SetActive(room && HintCache.HasHint(ArchipelagoChests.UpgradeItem));
        }

        static string Description()
        {
            var chests = ArchipelagoChests.Extra;
            var word = chests == 1 ? "chest" : "chests";
            return "Each step adds " + chests + " Archipelago " + word + " and cuts their silver price by " + ArchipelagoChests.Discount + "%.";
        }

        static void CopyIcon(ShopContainer from, ShopContainer to)
        {
            if (to == null)
                return;
            var source = Cache.FindChild(from.transform, "Icon")?.GetComponent<RawImage>();
            var dest = Cache.FindChild(to.transform, "Icon")?.GetComponent<RawImage>();
            if (source == null || dest == null || source.texture == null)
                return;
            dest.texture = source.texture;
            dest.color = Color.white;
        }

        static void SetNamed(Transform root, string contains, bool on)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                if (child.name.Contains(contains))
                    child.gameObject.SetActive(on);
            }
        }
    }
}
