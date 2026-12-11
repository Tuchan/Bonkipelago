#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts._Data.ShopItems;
using Il2CppTMPro;
#else
using Assets.Scripts._Data.ShopItems;
using TMPro;
#endif
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal enum ShopNameMode
    {
        Off,
        Both,
        Slot,
    }

    internal static class ShopOffers
    {
        sealed class Offer
        {
            public long Id;
            public int Price;
            public string Name;
            public string Item;
            public string Player;
            public int Characters;
            public bool LookingUpReward;
        }

        static readonly List<Offer> Offers = new();
        static readonly HashSet<long> Bought = new();
        static readonly Color BuyColor = new(0f, 0.74f, 1f, 1f);
        static readonly Color BoughtNameColor = new Color32(0, 195, 255, 255);
        const string FooterNamePath = "Footer/Content/NameAndDesc/T_Name";
        static int Baseline;
        static ShopNameMode Names;

        public static void Configure(object slotData)
        {
            Offers.Clear();
            Bought.Clear();
            Names = ShopNameMode.Off;
            Baseline = 0;
            JToken token = slotData as JToken;
            if (token == null && slotData != null)
                token = JToken.FromObject(slotData);
            if (token is not JObject slot)
                return;
            Names = NamesMode(slot["shop_names"]);
            if (slot["character_baseline"] != null && slot["character_baseline"].Type == JTokenType.Integer)
                Baseline = Math.Max(0, slot["character_baseline"].Value<int>());
            if (slot["shop_offers"] is not JArray rows)
                return;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i] is not JObject entry)
                    continue;
                var id = entry["id"] != null ? entry["id"].Value<long>() : 0;
                var price = entry["price"] != null ? entry["price"].Value<int>() : 0;
                var name = entry["name"]?.ToString();
                var item = entry["item"]?.ToString() ?? "";
                var player = entry["player"]?.ToString() ?? "";
                var characters = entry["characters"] != null ? entry["characters"].Value<int>() : 0;
                if (id == 0 || string.IsNullOrEmpty(name))
                    continue;
                if (price < 0)
                    price = 0;
                if (characters < 0)
                    characters = 0;
                Offers.Add(new Offer
                {
                    Id = id,
                    Price = price,
                    Name = name,
                    Item = item,
                    Player = player,
                    Characters = characters,
                });
            }
        }

        public static bool IsOffer(ShopContainer row)
        {
            return row != null && row.name.StartsWith("ShopOffer ");
        }

        public static void Sync(ShopWindow window)
        {
            var content = ListContent(window);
            if (content == null)
                return;

            var changed = false;
            var seen = new HashSet<long>();
            for (int i = 0; i < Offers.Count; i++)
            {
                var offer = Offers[i];
                seen.Add(offer.Id);
                var row = Find(content, offer.Id);
                if (row == null)
                {
                    row = Create(window, content, offer);
                    changed = true;
                }
                if (!row.gameObject.activeSelf)
                {
                    row.gameObject.SetActive(true);
                    changed = true;
                }
                Paint(window, row, offer);
            }

            for (int i = content.childCount - 1; i >= 0; i--)
            {
                var child = content.GetChild(i);
                if (!child.name.StartsWith("ShopOffer "))
                    continue;
                if (long.TryParse(child.name.Substring("ShopOffer ".Length), out var id) && seen.Contains(id))
                    continue;
                UnityEngine.Object.DestroyImmediate(child.gameObject);
                changed = true;
            }

            if (changed)
                LayoutRebuilder.ForceRebuildLayoutImmediate(content.GetComponent<RectTransform>());
        }

        public static void Show(ShopWindow window, ShopContainer row)
        {
            var offer = FindOffer(IdOf(row));
            if (offer == null)
                return;
            if (RoomRules.IsCheckConfirmed(offer.Id))
                LookUpReward(offer);

            window.currentContainer = row;
            var footer = window.shopFooter;
            var name = Cache.FindChild(footer.transform, FooterNamePath);
            if (name != null)
                Utils.SetTextAndDisableLocalization(name, Label(offer));
            Utils.SetTextAndDisableLocalization(footer.t_description.transform, Description(offer));
            CopyIcon(row, footer.shopContainer);
            if (footer.shopContainer != null && footer.shopContainer.levelsParent != null)
                footer.shopContainer.levelsParent.gameObject.SetActive(false);
            Paint(window, row, offer);

            if (IsBought(offer.Id))
            {
                footer.buy.SetActive(false);
                return;
            }

            footer.buy.SetActive(true);
            var button = window.btnBuy;
            button.gameObject.SetActive(true);
            window.t_buy.gameObject.SetActive(true);
            var buy = offer.Price + " <sprite name=\"silver\">";
            Utils.SetTextAndDisableLocalization(window.t_buy.transform, buy);
            Utils.SetCustomButton(button.gameObject, "Buy", "Buy", BuyColor, () => Buy(window, row, offer));
        }

        static void Buy(ShopWindow window, ShopContainer row, Offer offer)
        {
            if (IsBought(offer.Id))
                return;
            var missing = Missing(offer);
            if (missing != null)
            {
                Utils.ShowPopup(missing, window.btnBuy.transform.position);
                return;
            }
            var save = SaveManager.Instance.progression;
            if (save.silver < offer.Price)
            {
                Utils.ShowPopup("Not enough silver", window.btnBuy.transform.position);
                return;
            }

            AudioManager.Instance.purchaseSfx.Play(0f, 1f);
            save.RemoveSilver(offer.Price);
            SaveManager.Instance.SaveProgression();
            Bought.Add(offer.Id);
            Network.CompleteLocationId(offer.Id);
            Paint(window, row, offer);
            if (window.currentContainer == row)
            {
                window.btnBuy.StopHover();
                Utils.UnselectElement();
                Show(window, row);
            }
        }

        static ShopContainer Create(ShopWindow window, Transform content, Offer offer)
        {
            var template = Template(window);
            var row = UnityEngine.Object.Instantiate(template.gameObject, content).GetComponent<ShopContainer>();
            Cache.InvalidateObjects<ShopContainer>();
            row.name = "ShopOffer " + offer.Id;
            row.data = null;
            var icon = Cache.FindChild(row.transform, "Icon")?.GetComponent<RawImage>();
            if (icon != null && Items.LogoSmallOutlineColorTexture != null)
            {
                icon.texture = Items.LogoSmallOutlineColorTexture;
                icon.color = Color.white;
            }
            SetNamed(row.transform, "Alert", false);
            SetNamed(row.transform, "ActivationToggle", false);
            SetNamed(row.transform, "BackgroundLocked", false);
            SetNamed(row.transform, "I_Hint", false);
            SetNamed(row.transform, "BackgroundUnlocked", true);

            var levels = row.levelsParent;
            if (levels != null)
                for (int i = 1; i < levels.childCount; i++)
                    levels.GetChild(i).gameObject.SetActive(false);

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
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                if (row.data != null && row.data.eShopItem == EShopItem.Toggler && row.levelsParent != null && row.levelsParent.childCount > 5)
                    return row;
            }
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].levelsParent != null && rows[i].levelsParent.childCount > 5)
                    return rows[i];
            }
            return rows[0];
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

        static ShopContainer Find(Transform content, long id)
        {
            var name = "ShopOffer " + id;
            for (int i = 0; i < content.childCount; i++)
            {
                var child = content.GetChild(i);
                if (child.name == name)
                    return child.GetComponent<ShopContainer>();
            }
            return null;
        }

        static Offer FindOffer(long id)
        {
            for (int i = 0; i < Offers.Count; i++)
            {
                if (Offers[i].Id == id)
                    return Offers[i];
            }
            return null;
        }

        static long IdOf(ShopContainer row)
        {
            long.TryParse(row.name.Substring("ShopOffer ".Length), out var id);
            return id;
        }

        static string Label(Offer offer)
        {
            var item = VisibleItemName(offer);
            if (item != null)
                return item;
            if (RoomRules.Casual && Names == ShopNameMode.Slot && !IsBought(offer.Id))
                return "???";
            return offer.Name;
        }

        static string VisibleItemName(Offer offer)
        {
            if (!string.IsNullOrEmpty(offer.Item)
                && (RoomRules.IsCheckConfirmed(offer.Id) || (RoomRules.Casual && Names == ShopNameMode.Both)))
                return offer.Item;
            return null;
        }

        static string Description(Offer offer)
        {
            var bought = IsBought(offer.Id);
            var missing = bought ? null : Missing(offer);
            if (missing != null)
                return missing;
            if ((RoomRules.IsCheckConfirmed(offer.Id) || (RoomRules.Casual && Names != ShopNameMode.Off))
                && !string.IsNullOrEmpty(offer.Player))
                return "For " + offer.Player;
            return "";
        }

        static void LookUpReward(Offer offer)
        {
            if (offer.LookingUpReward || (!string.IsNullOrEmpty(offer.Item) && !string.IsNullOrEmpty(offer.Player)))
                return;
            var session = Network.session;
            if (!Network.RoomConnected)
                return;

            offer.LookingUpReward = true;
            LocationScouts.GetAsync(session, offer.Id).ContinueWith(task => Utils.RunLater(() =>
            {
                offer.LookingUpReward = false;
                if (!Network.RoomConnected || session != Network.session || !task.IsCompletedSuccessfully || task.Result.Length != 1)
                    return;
                var item = task.Result[0];
                var player = session.Players.GetPlayerInfo(item.Player);
                offer.Item = session.Items.GetItemName(item.Item, player?.Game) ?? $"Item {item.Item}";
                offer.Player = player?.Name ?? $"Slot {item.Player}";
                Network.MenuRefreshPending = true;
            }));
        }

        static string Missing(Offer offer)
        {
            if (offer.Characters <= 0)
                return null;
            var missing = Baseline + offer.Characters - OwnedCharacters();
            if (missing <= 0)
                return null;
            return missing == 1 ? "Need 1 more character" : "Need " + missing + " more characters";
        }

        static int OwnedCharacters()
        {
            return SessionCache.Characters;
        }

        static void Paint(ShopWindow window, ShopContainer row, Offer offer)
        {
            var levels = row.levelsParent;
            if (levels == null || levels.childCount == 0)
                return;

            var itemName = BonkipelagoSettings.ShowShopItemNames ? VisibleItemName(offer) : null;
            var filled = IsBought(offer.Id);
            levels.gameObject.SetActive(true);
            var square = levels.GetChild(0);
            square.gameObject.SetActive(itemName == null);
            if (itemName == null && square.childCount > 0)
                square.GetChild(0).gameObject.SetActive(filled);
            PaintItemName(window, row, itemName, filled);
        }

        static void PaintItemName(ShopWindow window, ShopContainer row, string itemName, bool filled)
        {
            const string labelName = "T_ShopItemName";
            const float extraBarHeight = 20f;
            var levels = row.levelsParent;
            var label = levels.Find(labelName)?.GetComponent<TextMeshProUGUI>();
            var show = itemName != null;
            if (label == null)
            {
                if (!show)
                    return;

                var go = new GameObject(labelName);
                go.SetActive(false);
                go.transform.SetParent(levels, false);
                var rect = go.AddComponent<RectTransform>();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = new Vector2(8f, 4f);
                rect.offsetMax = new Vector2(-8f, -4f);
                go.AddComponent<LayoutElement>().ignoreLayout = true;

                label = go.AddComponent<TextMeshProUGUI>();
                var title = Cache.FindChild(window.shopFooter.transform, FooterNamePath)?.GetComponent<TextMeshProUGUI>();
                if (title != null)
                {
                    label.font = title.font;
                    label.fontSharedMaterial = title.fontSharedMaterial;
                }
                label.alignment = TextAlignmentOptions.Center;
                label.enableAutoSizing = true;
                label.fontSizeMin = 16f;
                label.fontSizeMax = 30f;
                label.enableWordWrapping = true;
                label.overflowMode = TextOverflowModes.Ellipsis;
                label.raycastTarget = false;
                label.richText = false;
            }

            var text = itemName ?? "";
            if (label.text != text)
                label.text = text;
            var color = filled ? BoughtNameColor : Color.white;
            if (label.color != color)
                label.color = color;
            if (label.gameObject.activeSelf == show)
                return;

            var direction = show ? 1f : -1f;
            var bar = levels.GetComponent<RectTransform>();
            bar.sizeDelta += new Vector2(0f, extraBarHeight * direction);
            var icon = row.transform.Find("Icon")?.GetComponent<RectTransform>();
            if (icon != null)
            {
                icon.offsetMin += new Vector2(extraBarHeight / 2f, extraBarHeight) * direction;
                icon.offsetMax -= new Vector2(extraBarHeight / 2f, 0f) * direction;
            }
            label.gameObject.SetActive(show);
        }

        static ShopNameMode NamesMode(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null)
                return ShopNameMode.Off;
            if (token.Type == JTokenType.Integer)
            {
                var mode = (ShopNameMode)token.Value<int>();
                if (mode == ShopNameMode.Both || mode == ShopNameMode.Slot)
                    return mode;
                return ShopNameMode.Off;
            }
            if (token.Type == JTokenType.Boolean)
                return token.Value<bool>() ? ShopNameMode.Both : ShopNameMode.Off;
            var text = token.ToString().Trim().ToLowerInvariant();
            if (text == "slot" || text == "2")
                return ShopNameMode.Slot;
            if (text == "both" || text == "on" || text == "true" || text == "1")
                return ShopNameMode.Both;
            return ShopNameMode.Off;
        }

        static bool IsBought(long id)
        {
            if (Bought.Contains(id))
                return true;
            return SessionCache.IsChecked(id);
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
