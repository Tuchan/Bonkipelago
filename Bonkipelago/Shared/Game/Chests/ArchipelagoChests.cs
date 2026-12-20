#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Actors.Player;
using Il2CppAssets.Scripts.Game.Spawning;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Chests;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Interactables;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Items;
using Il2CppAssets.Scripts.Saves___Serialization.SaveFiles;
using Il2CppAssets.Scripts.Utility;
using Il2CppTMPro;
#else
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Game.Spawning;
using Assets.Scripts.Inventory__Items__Pickups.Chests;
using Assets.Scripts.Inventory__Items__Pickups.Interactables;
using Assets.Scripts.Inventory__Items__Pickups.Items;
using Assets.Scripts.Saves___Serialization.SaveFiles;
using Assets.Scripts.Utility;
using TMPro;
#endif
using System;
using System.Collections.Generic;
using Archipelago.MultiClient.Net.Enums;
using Newtonsoft.Json.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Bonkipelago
{
    internal static partial class ArchipelagoChests
    {
        static readonly Color TrapRed = new Color(1f, 0.14509803f, 0.1537353f, 1f);

        static readonly HashSet<int> Ids = new();
        static readonly HashSet<int> Spent = new();
        static readonly List<InteractableChest> WaitingForTexture = new();
        static readonly List<InteractableChest> WaitingForMesh = new();
        static readonly List<InteractableChest> WaitingForIcon = new();
        static readonly List<int> _prices = new();
        static string _formula = ChestPrice.DefaultFormula;
        static int _ordinaryPrice = 50;
        static int _starting = 3;
        static int _steps;
        static int _extra = 1;
        static int _discount = 5;

        static bool _arm;
        static InteractableChest _pending;
        static int _token;
        static bool _scouting;
        static bool _committing;
        static bool _paid;
        static bool _emptyHandled;
        static ChestWindowUi _window;
        static long _rewardLocationId;
        static Vector2 _openButtonSize;
        static Vector2 _openButtonPosition;
        static bool _openButtonSizeSaved;
        static float _priceLayoutUntil;

        internal static bool AllowVanillaOpen;
        static Texture2D _texture;
        static bool _textureLoading;
        static Mesh _mesh;
        static bool _meshLoading;
        static Texture2D _icon;
        static bool _iconLoading;
        static Material _openingMaterial;
        static Mesh _openingMesh;
        static Mesh _openingSkinned;
        static bool _openingMeshLoading;
        static bool _openingMeshMissing;
        static SkinnedMeshRenderer _openingRenderer;

        internal static ItemData ForcedItem;

        static readonly TrapRoll[] TrapRolls =
        {
            new(EItemRarity.Rare, "assets/rollchest_2.wav", "assets/skip_2.wav"),
            new(EItemRarity.Epic, "assets/rollchest_3.wav", "assets/skip_3.wav"),
            new(EItemRarity.Legendary, "assets/trap_buildup.ogg", "assets/trap_skip.ogg")
        };
        static bool _trapAudioRequested;
        static TrapRoll _trapRoll;
        static (AudioClip Buildup, AudioClip Skip)? _stockTrapClips;
        static bool _hitAudioMuted;
        static ChestOpening _trapOpening;
        static bool _holdOpenClick;
        internal static bool SkipArmed { get; set; }
        internal static int SkipFrame { get; set; }
        static bool _trapSpinningSeen;
        static bool _trapHit;
        static bool _rollLive;
        static bool _glowSaved;
        static ParticleSystem.MinMaxGradient _stockGlow;
        static bool _shineSaved;
        static ParticleSystem.MinMaxGradient _stockShine;

        internal static bool RecordingUse;
        static readonly Dictionary<int, ShrineInformationPrefab> TrackerRows = new();

        internal const string UpgradeItem = "Shop - Archipelago Chest";
        internal static string InteractionText => NextPrice() + " <sprite name=\"silver\">";

        static readonly HashSet<long> InstantChecks = new();

        static object _chestIndexSource;
        static int _chestIndexCount = -1;
        static readonly Dictionary<string, List<(long Id, int Number)>> ChestLocations = new(StringComparer.Ordinal);

        static void EnsureChestIndex()
        {
            var session = Network.session;
            var locations = session?.Locations.AllLocations;
            var count = locations == null ? 0 : locations.Count;
            if (ReferenceEquals(_chestIndexSource, session) && _chestIndexCount == count && count > 0) return;
            ChestLocations.Clear();
            _chestIndexSource = null;
            _chestIndexCount = -1;
            if (session == null || count <= 0) return;
            foreach (var id in locations)
            {
                var name = session.Locations.GetLocationNameFromId(id, "Megabonk");
                if (!TryChestNumber(name, out var number)) continue;
                var character = name.Substring(name.IndexOf(" - ", StringComparison.Ordinal) + 3);
                if (!ChestLocations.TryGetValue(character, out var list))
                    ChestLocations[character] = list = new();
                list.Add((id, number));
            }
            _chestIndexSource = session;
            _chestIndexCount = count;
        }

        internal static IEnumerable<long> CharacterCheckIds(string character)
        {
            EnsureChestIndex();
            if (!ChestLocations.TryGetValue(character, out var locations))
                yield break;
            foreach (var location in locations)
            {
                if (SessionCache.IsAvailable(location.Id))
                    yield return location.Id;
            }
        }

        internal static void CharacterProgress(string character, out int opened, out int total)
        {
            opened = 0;
            total = 0;
            if (Network.session == null || string.IsNullOrEmpty(character))
                return;

            foreach (var id in CharacterCheckIds(character))
            {
                total++;
                if (SessionCache.IsChecked(id) || InstantChecks.Contains(id))
                    opened++;
            }
        }

        static bool TryNextLocation(out long locationId, out int number)
        {
            locationId = 0;
            number = 0;
            var session = Network.session;
            if (session == null)
                return false;

            var character = Data.CharacterData[MyPlayer.Instance.character].GetInternalName();
            EnsureChestIndex();
            if (!ChestLocations.TryGetValue(character, out var locations)) return false;
            var bestNumber = 0;
            long best = long.MaxValue;
            var found = false;
            foreach (var location in locations)
            {
                if (!SessionCache.IsAvailable(location.Id) || SessionCache.IsChecked(location.Id) || InstantChecks.Contains(location.Id))
                    continue;
                if (location.Id < best)
                {
                    best = location.Id;
                    bestNumber = location.Number;
                    found = true;
                }
            }
            if (!found)
                return false;
            locationId = best;
            number = bestNumber;
            return true;
        }

        static bool TryChestNumber(string name, out int number)
        {
            number = 0;
            if (string.IsNullOrEmpty(name))
                return false;
            var prefix = name.StartsWith("AP Chest ", StringComparison.Ordinal) ? "AP Chest "
                : name.StartsWith("Chest ", StringComparison.Ordinal) ? "Chest "
                : null;
            if (prefix == null)
                return false;
            var split = name.IndexOf(" - ", StringComparison.Ordinal);
            if (split <= prefix.Length)
                return false;
            return int.TryParse(name.Substring(prefix.Length, split - prefix.Length), out number) && number > 0;
        }

        static bool CanPay(InteractableChest chest)
        {
            var save = SaveManager.Instance != null ? SaveManager.Instance.progression : null;
            return save != null && save.silver >= NextPrice();
        }

        internal static int NextPrice()
        {
            if (!TryNextLocation(out _, out var number))
                return Discounted(_ordinaryPrice);
            var index = Math.Max(0, number - 1);
            return Discounted(ChestPrice.ForChest(_prices, _formula, index));
        }

        internal static int Steps => _steps;

        internal static int Extra => _extra;

        internal static int Discount => _discount;

        internal static int Received()
        {
            return SessionCache.ItemCount("Shop - Archipelago Chest");
        }

        static int SpawnTotal()
        {
            var received = Received();
            if (received > _steps)
                received = _steps;
            return _starting + received * _extra;
        }

        static int Discounted(int price)
        {
            var received = Received();
            if (received > _steps)
                received = _steps;
            var cut = received * _discount;
            if (cut <= 0)
                return price;
            if (cut > 100)
                cut = 100;
            var whole = (price * (100L - cut) + 50) / 100;
            if (whole > ChestPrice.MaxPrice)
                return ChestPrice.MaxPrice;
            return (int)whole;
        }

        internal static void Configure(object slotData)
        {
            InstantChecks.Clear();
            _prices.Clear();
            _formula = ChestPrice.DefaultFormula;
            _starting = 3;
            _steps = 0;
            _extra = 1;
            _discount = 5;
            _ordinaryPrice = 50;
            JToken token = slotData as JToken;
            if (token == null && slotData != null)
                token = JToken.FromObject(slotData);
            if (token is JObject slot)
            {
                _starting = ReadCount(slot, "archipelago_chests", 3, 0, 10);
                _steps = ReadCount(slot, "chest_upgrade_steps", 0, 0, 20);
                _extra = ReadCount(slot, "chest_upgrade_chests", 1, 0, 20);
                _discount = ReadCount(slot, "chest_upgrade_discount", 5, 0, 100);
                if (slot["chest_silver_prices"] is JArray prices)
                {
                    for (var i = 0; i < prices.Count && _prices.Count < 100; i++)
                    {
                        if (TryPrice(prices[i], out var price))
                            _prices.Add(price);
                    }
                }
                if (slot["chest_silver_formula"]?.Type == JTokenType.String)
                {
                    var text = slot["chest_silver_formula"].ToString().Trim();
                    if (text.Length > 0 && text.Length <= 500)
                        _formula = text;
                }
                _ordinaryPrice = ReadCount(slot, "ordinary_chest_price", 50, 0, 999999999);
            }
            if (_steps > 0) LoadWorldModel();
            RefreshHud();
        }

        internal static void ResetPaid()
        {
            RefreshHud();
        }

        internal static void RefreshHud()
        {
            foreach (var text in Cache.FindAllObjects<TextMeshProUGUI>())
            {
                if (text == null || text.name != "T_ChestPrice" || !text.gameObject.scene.IsValid())
                    continue;
                var parent = text.transform.parent;
                var existing = Cache.FindChild(parent, "T_ArchipelagoChestPrice");
                if (!Network.IsConnectionActive())
                {
                    if (existing != null)
                        existing.gameObject.SetActive(false);
                    continue;
                }
                TextMeshProUGUI label;
                if (existing == null)
                {
                    var clone = UnityEngine.Object.Instantiate(text.gameObject, parent);
                    clone.name = "T_ArchipelagoChestPrice";
                    label = clone.GetComponent<TextMeshProUGUI>();
                }
                else
                {
                    label = existing.GetComponent<TextMeshProUGUI>();
                }
                var rect = label.rectTransform;
                rect.anchorMin = new Vector2(1f, 1f);
                rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(1f, 1f);
                rect.anchoredPosition = new Vector2(-642f, -34.7f);
                rect.sizeDelta = new Vector2(350f, 50f);
                label.spriteAsset = null;
                var texture = Items.LogoSmallOutlineColorTexture != null ? Items.LogoSmallOutlineColorTexture : _icon;
                if (texture == null)
                    EnsureIcon();
                var iconSize = label.fontSize * 1.15f;
                var gap = texture != null ? "<space=" + iconSize.ToString(System.Globalization.CultureInfo.InvariantCulture) + ">" : "";
                label.text = gap + "<sprite name=silver>" + NextPrice();
                label.gameObject.SetActive(true);
                PlaceHudIcon(label, texture, iconSize);
            }
        }

        static int ReadCount(JObject slot, string key, int fallback, int min, int max)
        {
            var token = slot[key];
            if (token == null || (token.Type != JTokenType.Integer && token.Type != JTokenType.Float))
                return fallback;
            var value = (int)Math.Round(token.Value<double>());
            if (value < min)
                return min;
            if (value > max)
                return max;
            return value;
        }

        static bool TryPrice(JToken token, out int price)
        {
            price = 0;
            if (token.Type != JTokenType.Integer && token.Type != JTokenType.Float)
                return false;
            var value = token.Value<double>();
            if (double.IsNaN(value) || double.IsInfinity(value))
                return false;
            var whole = Math.Round(value);
            if (Math.Abs(value - whole) > 0.0001 || whole < 0 || whole > ChestPrice.MaxPrice)
                return false;
            price = (int)whole;
            return true;
        }

        internal static bool IsShowing()
        {
            return _pending != null;
        }

        internal static bool IsExiting()
        {
            return _pending != null && !_paid && !_committing;
        }

    }
}
