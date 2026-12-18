#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts._Data.Tomes;
using Il2CppAssets.Scripts.UI.DynamicWindows;
using Il2CppTMPro;
using Il2CppAssets.Scripts.Saves___Serialization.Progression.Achievements;
using Il2CppAssets.Scripts.UI.HUD;
#else
using Assets.Scripts._Data.Tomes;
using Assets.Scripts.UI.DynamicWindows;
using TMPro;
using Assets.Scripts.Saves___Serialization.Progression.Achievements;
using Assets.Scripts.UI.HUD;
#endif
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Il2CppInterop.Runtime;
using Newtonsoft.Json.Linq;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Localization;
using UnityEngine.UI;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.Settings;

namespace Bonkipelago
{
    internal static class Utils
    {
        internal static class TextColors
        {
            internal const string UserColor = "#FFD700";
            internal const string ItemColor = "#00BFFF";
            internal const string TextColor = "#888888";
        }

        private static readonly Dictionary<string, AssetBundle> _loadedBundles = new Dictionary<string, AssetBundle>();
        private static readonly Dictionary<string, Il2CppSystem.IO.MemoryStream> _bundleStreams = new();
        private static readonly HashSet<string> _bundlesLoading = new HashSet<string>();
        private static readonly System.Collections.Concurrent.ConcurrentQueue<Action> _mainThreadQueue = new();
        static readonly HashSet<string> ProgressItems = new();

        public static void RunLater(Action action)
        {
            if (action == null) return;
            _mainThreadQueue.Enqueue(action);
        }

        public static void DrainMainThreadQueue()
        {
            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            int processed = 0;
            while (_mainThreadQueue.TryDequeue(out var action))
            {
                var actionStarted = BonkipelagoSettings.DebugLoggingEnabled
                    ? System.Diagnostics.Stopwatch.GetTimestamp()
                    : 0;
                try { action(); }
                catch (Exception e) { Log.Error($"(RunLater): Action error: {e}"); }
                if (actionStarted != 0)
                {
                    var elapsedMs = (System.Diagnostics.Stopwatch.GetTimestamp() - actionStarted)
                        * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                    if (elapsedMs >= 100)
                        Log.Warning($"[Performance] Main-thread callback {action.Method.DeclaringType?.Name}.{action.Method.Name} took {elapsedMs:F1} ms");
                }
                if (++processed >= 64 || System.Diagnostics.Stopwatch.GetTimestamp() - started
                    >= System.Diagnostics.Stopwatch.Frequency / 500)
                    break;
            }
        }

        public static void RunNextFrame(Action action)
        {
            if (action == null) return;
            Loader.StartCoroutine(RunNextFrameCoroutine(action));
        }

        private static IEnumerator RunNextFrameCoroutine(Action action)
        {
            yield return new WaitForEndOfFrame();
            action?.Invoke();
        }

        public static void RunAfterDelay(float seconds, Action action)
        {
            if (action == null) return;
            Loader.StartCoroutine(RunAfterDelayCoroutine(seconds, action));
        }

        private static IEnumerator RunAfterDelayCoroutine(float seconds, Action action)
        {
            yield return new WaitForSeconds(seconds);
            action?.Invoke();
        }

        private const string BundleName = "bonkipelago_assets";

        public static void LoadTextureFromAssetBundleAsync(string assetName, Action<Texture2D> onLoaded)
        {
            Loader.StartCoroutine(LoadTextureFromAssetBundleCoroutine(BundleName, assetName, onLoaded));
        }

        private static IEnumerator OpenBundle(string bundleName, Action<AssetBundle> onOpened)
        {
            while (_bundlesLoading.Contains(bundleName))
                yield return null;

            if (_loadedBundles.TryGetValue(bundleName, out var cached))
            {
                onOpened(cached);
                yield break;
            }

            _bundlesLoading.Add(bundleName);
            Il2CppSystem.IO.MemoryStream bundleStream = null;
            try
            {
                AssetBundleCreateRequest request;
                try
                {
                    using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(bundleName);
                    if (stream == null)
                        throw new InvalidOperationException($"{bundleName} is not embedded");
                    using var memory = new MemoryStream();
                    stream.CopyTo(memory);
                    var bytes = memory.ToArray();
                    bundleStream = new Il2CppSystem.IO.MemoryStream(bytes);
                    Log.Msg($"AssetBundle LoadFromStreamAsync start {bundleName} size={bytes.Length} bytes");
                    request = AssetBundle.LoadFromStreamAsync(bundleStream);
                }
                catch (Exception e)
                {
                    Log.Error($"AssetBundle LoadFromStreamAsync threw: {e}");
                    onOpened(null);
                    yield break;
                }

                if (request == null)
                {
                    Log.Error($"AssetBundle LoadFromStreamAsync returned no request for {bundleName}");
                    onOpened(null);
                    yield break;
                }

                yield return request;

                AssetBundle bundle;
                try
                {
                    bundle = request.assetBundle;
                }
                catch (Exception e)
                {
                    Log.Error($"AssetBundle result threw: {e}");
                    onOpened(null);
                    yield break;
                }

                if (bundle == null)
                {
                    Log.Error($"AssetBundle result is null for {bundleName}. Unity rejected the embedded bundle.");
                    onOpened(null);
                    yield break;
                }

                _loadedBundles[bundleName] = bundle;
                _bundleStreams[bundleName] = bundleStream;
                bundleStream = null;
                Log.Msg($"AssetBundle cached {bundle.name}");
                onOpened(bundle);
            }
            finally
            {
                bundleStream?.Dispose();
                _bundlesLoading.Remove(bundleName);
            }
        }

        private static IEnumerator LoadTextureFromAssetBundleCoroutine(string bundleName, string assetName, Action<Texture2D> onLoaded)
        {
            AssetBundle bundle = null;
            var open = OpenBundle(bundleName, loaded => bundle = loaded);
            while (open.MoveNext())
                yield return open.Current;

            if (bundle == null)
            {
                onLoaded?.Invoke(null);
                yield break;
            }

            if (_loadedBundles.ContainsKey(bundleName))
                Log.Msg($"Using AssetBundle for {assetName}");

            Texture2D texture = null;

            var textureRequest = bundle.LoadAssetAsync<Texture2D>(assetName);
            yield return textureRequest;
            if (textureRequest.asset != null)
            {
                texture = textureRequest.asset.TryCast<Texture2D>();
                if (texture != null)
                    Log.Msg($"Loaded as Texture2D: {assetName}");
            }

            if (texture == null)
            {
                var spriteRequest = bundle.LoadAssetAsync<Sprite>(assetName);
                yield return spriteRequest;
                if (spriteRequest.asset != null)
                {
                    var sprite = spriteRequest.asset.TryCast<Sprite>();
                    if (sprite != null)
                    {
                        texture = sprite.texture;
                        Log.Msg($"Loaded as Sprite: {assetName}");
                    }
                }
            }

            if (texture == null)
                Log.Error($"Failed to load texture '{assetName}' from AssetBundle: {bundleName}");

            onLoaded?.Invoke(texture);
            yield return null;
        }

        public static void LoadMeshFromAssetBundleAsync(string assetName, Action<Mesh> onLoaded)
        {
            Loader.StartCoroutine(LoadMeshFromAssetBundleCoroutine(BundleName, assetName, onLoaded));
        }

        private static IEnumerator LoadMeshFromAssetBundleCoroutine(string bundleName, string assetName, Action<Mesh> onLoaded)
        {
            AssetBundle bundle = null;
            var open = OpenBundle(bundleName, loaded => bundle = loaded);
            while (open.MoveNext())
                yield return open.Current;

            if (bundle == null)
            {
                onLoaded?.Invoke(null);
                yield break;
            }

            var request = bundle.LoadAssetAsync<Mesh>(assetName);
            yield return request;
            var mesh = request.asset != null ? request.asset.TryCast<Mesh>() : null;
            if (mesh == null)
                Log.Error($"Failed to load mesh '{assetName}' from AssetBundle: {bundleName}");
            else
                Log.Msg($"Loaded mesh: {assetName}");
            onLoaded?.Invoke(mesh);
        }

        public static void LoadAudioClipFromAssetBundleAsync(string assetName, Action<AudioClip> onLoaded)
        {
            Loader.StartCoroutine(LoadAudioClipFromAssetBundleCoroutine(BundleName, assetName, onLoaded));
        }

        private static IEnumerator LoadAudioClipFromAssetBundleCoroutine(string bundleName, string assetName, Action<AudioClip> onLoaded)
        {
            AssetBundle bundle = null;
            var open = OpenBundle(bundleName, loaded => bundle = loaded);
            while (open.MoveNext())
                yield return open.Current;

            if (bundle == null)
            {
                onLoaded?.Invoke(null);
                yield break;
            }

            var request = bundle.LoadAssetAsync<AudioClip>(assetName);
            yield return request;
            var clip = request.asset != null ? request.asset.TryCast<AudioClip>() : null;
            if (clip == null)
                Log.Error($"Failed to load audio clip '{assetName}' from AssetBundle: {bundleName}");
            else
                Log.Msg($"Loaded audio clip: {assetName}");
            onLoaded?.Invoke(clip);
        }

        public static LocalizedString CreateLocalizedString(string table, string uid, string value)
        {
            var stringTable = LocalizationSettings.StringDatabase.GetTable(table);
            if (stringTable == null)
            {
                Log.Error($"String table {table} not found");
                return null;
            }
            stringTable.AddEntry(uid, value);
            return new LocalizedString(stringTable.TableCollectionName, uid);
        }

        public static void SetTextAndDisableLocalization(Transform textObject, string value)
        {
            if (textObject == null)
                return;

            var localization = textObject.GetComponent<LocalizeStringEvent>() ?? textObject.GetComponentInParent<LocalizeStringEvent>();
            if (localization != null)
                localization.enabled = false;

            var text = textObject.GetComponent<TextMeshProUGUI>() ?? textObject.GetComponentInChildren<TextMeshProUGUI>();
            if (text != null)
                text.text = value;
        }

        public static void SetCustomButton(GameObject gameObject, string name, string text, Color color, Action onClick)
        {
            gameObject.name = "B_" + name;
            var textObject = Cache.GetChild(gameObject, "T_Text");
            if (textObject != null)
                Utils.SetTextAndDisableLocalization(textObject.transform, text);
            var button = gameObject.GetComponent<Button>();
            if (button == null) return;
            var myButtonNormal = gameObject.GetComponent<MyButtonNormal>();
            myButtonNormal.SetColor(color);
            myButtonNormal.defaultColor = color;
            myButtonNormal.hoverColor = new Color(color.r, color.g, color.b, 0.5f);
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener((UnityAction)(() =>
            {
                if (myButtonNormal != null)
                    myButtonNormal.PlaySfx();
                onClick();
            }));
        }

        public static Transform FindAndCheckIfObjectExists(Transform parent, string path)
        {
            if (parent == null)
            {
                Log.Error($"(FindAndCheckIfObjectExists): Parent is null for path {path}");
                return null;
            }
            var obj = Cache.GetChild(parent.gameObject, path);
            if (obj == null)
            {
                Log.Error($"(FindAndCheckIfObjectExists): Object {path} not found in {parent.name}. Make sure it exists in the hierarchy.");
                return null;
            }
            return obj.transform;
        }

        public static Transform FindAndCheckIfObjectExists(GameObject parent, string path)
        {
            if (parent == null)
            {
                Log.Error($"(FindAndCheckIfObjectExists): Parent GameObject is null for path {path}");
                return null;
            }

            return FindAndCheckIfObjectExists(parent.transform, path);
        }

        public static string GetModVersion()
        {
            return Loader.Version;
        }

        public static string GetGameVersion()
        {
            return Application.version;
        }

        public static void LoadProgressItems(IDictionary<string, object> slot)
        {
            ProgressItems.Clear();
            var json = JObject.FromObject(slot);
            if (json["map_progress_items"] is JArray names)
                foreach (var name in names)
                    ProgressItems.Add(name.ToString());
        }

        public static int SlotProgress()
        {
            if (ProgressItems.Count == 0)
                return 100;
            var have = 0;
            foreach (var name in ProgressItems)
                if (SessionCache.ItemCount(name) > 0)
                    have++;
            return have * 100 / ProgressItems.Count;
        }

        public static bool IsOn(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null)
                return false;
            if (token.Type == JTokenType.Boolean)
                return token.Value<bool>();
            if (token.Type == JTokenType.Integer)
                return token.Value<long>() != 0;
            var text = token.ToString().Trim().ToLowerInvariant();
            return text != "false" && text != "off" && text != "no" && text != "0";
        }

        public static void ShowDynamicWindow(string title, string message, Il2CppSystem.Action onClose = null)
        {
            var ui = Cache.GetGameObject("AlwaysManagers/AlwaysUI");
            if (ui == null) return;
            var dynamicWindows = Cache.GetComponent<DynamicWindows>(ui);
            if (dynamicWindows == null) return;
            if (onClose != null)
                dynamicWindows.NewWindowPrompt(title, message, onClose);
            else
                dynamicWindows.NewWindow(title, message);
        }

        public static bool ShowDynamicWindow(string title, string message, string firstText, Color firstColor, Action onFirst, string secondText, Color secondColor, Action onSecond)
        {
            return ShowChoiceWindow(title, message, firstText, firstColor, onFirst,
                secondText, secondColor, onSecond, () => { });
        }

        static readonly Dictionary<int, Action> _choiceClose = new();

        public static bool ShowChoiceWindow(string title, string message, string acceptText, Color acceptColor, Action onAccept,
            string declineText, Color declineColor, Action onDecline, Action onDismiss = null, UI.UpdatePrompt update = null)
        {
            var ui = Cache.GetGameObject("AlwaysManagers/AlwaysUI");
            if (ui == null) return false;
            var dynamicWindows = Cache.GetComponent<DynamicWindows>(ui);
            if (dynamicWindows == null) return false;
            if (_choiceClose.Count > 0) return true;

            var existing = new HashSet<int>();
            foreach (var prompt in Cache.FindObjects<DWindowPrompt>(true))
                existing.Add(prompt.GetInstanceID());

            dynamicWindows.NewWindowPrompt(title, message, (Il2CppSystem.Action)(() => { }));
            Cache.InvalidateObjects<DWindowPrompt>();

            DWindowPrompt created = null;
            foreach (var prompt in Cache.FindObjects<DWindowPrompt>(true))
            {
                if (!existing.Contains(prompt.GetInstanceID()))
                {
                    created = prompt;
                    break;
                }
            }
            if (created == null) return false;

            var id = created.gameObject.GetInstanceID();
            _choiceClose[id] = onDismiss ?? onDecline;
            created.gameObject.AddComponent<ChoiceWindowWatcher>();

            void Choose(bool accept)
            {
                if (!TakeChoiceClose(id, out _))
                    return;
                created.Close();
                if (accept)
                    onAccept?.Invoke();
                else
                    onDecline?.Invoke();
            }

            void Dismiss()
            {
                if (!TakeChoiceClose(id, out var close)) return;
                created.Close();
                close?.Invoke();
            }

            var content = created.t_content;
            var sizer = content.GetComponent<TextSizer>();
            if (sizer != null && (update != null || content.preferredWidth > sizer.MaxSize.x))
            {
                var width = sizer.MaxSize.x + sizer.Padding.x;
                sizer.MaxSize = new Vector2(width, sizer.MaxSize.y);
                sizer.MinSize = new Vector2(width, sizer.MinSize.y);
                sizer.Padding = new Vector2(0f, sizer.Padding.y);
                sizer.Refresh();
            }
            update?.Configure(created, onAccept != null);

            void StyleButtons()
            {
                foreach (var button in created.GetComponentsInChildren<Button>(true))
                {
                    if (button.name == "B_Yes")
                        StylePromptButton(button, acceptText, acceptColor, () => Choose(true));
                    else if (button.name == "B_No")
                        StylePromptButton(button, declineText, declineColor, () => Choose(false));
                    else if (update != null && button.name == "B_ViewRelease")
                        StylePromptButton(button, "View release", new Color(0.24f, 0.61f, 0.89f), update.ViewRelease);
                    else if (button.name == "B_Back")
                        RewirePromptButton(button, Dismiss);

                    if (update != null && button.GetComponent<ButtonTextWrapper>() is { } wrapper)
                    {
                        wrapper.paddingX = 25;
                        wrapper.Refresh();
                    }
                }
            }

            StyleButtons();
            RunNextFrame(() =>
            {
                if (created == null || !_choiceClose.ContainsKey(id))
                    return;
                StyleButtons();
            });
            return true;
        }

        public static void DismissChoiceWindow()
        {
            if (_choiceClose.Count == 0) return;
            var closing = new List<int>(_choiceClose.Keys);
            _choiceClose.Clear();
            foreach (var prompt in Cache.FindObjects<DWindowPrompt>(true))
            {
                if (closing.Contains(prompt.gameObject.GetInstanceID()))
                    prompt.Close();
            }
        }

        internal static bool TakeChoiceClose(int id, out Action onClose)
        {
            if (_choiceClose.TryGetValue(id, out onClose))
            {
                _choiceClose.Remove(id);
                return true;
            }
            onClose = null;
            return false;
        }

        static void StylePromptButton(Button button, string label, Color color, Action onClick)
        {
            var text = Cache.FindChild(button.transform, "T_Text");
            if (text != null)
                SetTextAndDisableLocalization(text, label);

            var normal = button.GetComponent<MyButtonNormal>();
            if (normal != null)
            {
                normal.defaultColor = color;
                normal.hoverColor = new Color(color.r * 0.75f, color.g * 0.75f, color.b * 0.75f, 1f);
                normal.SetColor(color);
            }
            RewirePromptButton(button, onClick);
        }

        static void RewirePromptButton(Button button, Action onClick)
        {
            var normal = button.GetComponent<MyButtonNormal>();
            var basic = button.GetComponent<MyButton>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener((UnityAction)(() =>
            {
                if (normal != null)
                    normal.PlaySfx();
                else if (basic != null)
                    basic.PlaySfx();
                onClick();
            }));
        }

        public static Dictionary<TKey, TValue> CopyDictionary<TKey, TValue>(Il2CppSystem.Collections.Generic.Dictionary<TKey, TValue> source)
        {
            if (source == null) return null;
            var d = new Dictionary<TKey, TValue>();
            foreach (var kv in source)
                d[kv.Key] = kv.Value;
            return d;
        }

        public static string GetHintNameFromUnlockable(UnlockableBase unlockable)
        {
            var character = unlockable.TryCast<CharacterData>();
            if (character != null) return ItemNames.Character(character.GetInternalName());
            var weapon = unlockable.TryCast<WeaponData>();
            if (weapon != null) return ItemNames.Weapon(weapon.eWeapon.ToString());
            var tome = unlockable.TryCast<TomeData>();
            if (tome != null) return ItemNames.Tome(tome.eTome.ToString());
            var item = unlockable.TryCast<ItemData>();
            if (item != null) return ItemNames.Item(item.eItem.ToString());
            var hat = unlockable.TryCast<HatData>();
            if (hat != null) return ItemNames.Hat(hat.eHat.ToString());
            return null;
        }

        public static void UnselectElement()
        {
            var canvas = Cache.GetGameObject("AlwaysManagers/AlwaysUI/Canvas");
            var UIArrows = Cache.GetChild(canvas, "SelectionArrowNEW");
            var selectionArrow = Cache.GetComponent<SelectionArrow>(UIArrows);
            if (selectionArrow != null) selectionArrow.Hide();
        }

        public static void SelectElement(GameObject gameObject)
        {
            var canvas = Cache.GetGameObject("AlwaysManagers/AlwaysUI/Canvas");
            var UIArrows = Cache.GetChild(canvas, "SelectionArrowNEW");
            var selectionArrow = Cache.GetComponent<SelectionArrow>(UIArrows);
            var myButton = Cache.GetComponent<MyButton>(gameObject);
            if (myButton != null)
            {
                selectionArrow.OnButtonHover(myButton);
                return;
            }
            var rectTransform = Cache.GetComponent<RectTransform>(gameObject);
            selectionArrow.OnButtonHover(rectTransform);
        }

        static readonly Color PopupColor = new Color(0.7411765f, 0.13333334f, 0.13333334f, 1f);

        static UiTextPopup TextPopup()
        {
            var ui = Cache.FindObject<AlwaysUi>();
            return ui != null ? ui.UiTextPopup : null;
        }

        struct PendingScore
        {
            public string Left;
            public string Right;
            public float Until;
        }

        static readonly List<PendingScore> _scores = new();

        public static void ShowScore(string number, string text, bool numberFirst = true, bool positive = true, bool sound = true, float size = 1f)
        {
            var ui = Cache.FindObject<ScoreUi>();
            if (ui == null)
                return;
            var left = numberFirst ? number : text;
            var right = numberFirst ? text : number;
            ui.AddScore(left, right, positive, sound, size);
            Cache.InvalidateObjects<ScoreUiPrefab>();
            _scores.Add(new PendingScore
            {
                Left = left,
                Right = right,
                Until = Time.unscaledTime + 3f,
            });
        }

        public static void KeepScores()
        {
            if (_scores.Count == 0)
                return;
            var prefabs = Cache.FindObjects<ScoreUiPrefab>(true);
            var now = Time.unscaledTime;
            for (var i = _scores.Count - 1; i >= 0; i--)
            {
                var pending = _scores[i];
                var found = false;
                for (var p = 0; p < prefabs.Length; p++)
                {
                    var prefab = prefabs[p];
                    if (prefab.t_score == null || prefab.t_desc == null)
                        continue;
                    if (prefab.t_score.text != pending.Left || prefab.t_desc.text != pending.Right)
                        continue;
                    prefab.moveDesc = true;
                    found = true;
                }
                if (found || now > pending.Until)
                    _scores.RemoveAt(i);
            }
        }

        public static UiTextPopup ShowPopup(string message, Vector3? at = null)
        {
            var popup = TextPopup();
            if (popup == null)
                return null;
            var pos = at ?? PopupCenter();
            popup.SetText(message, pos, PopupColor, 0.75f);
            return popup;
        }

        public static void KeepPopup(string message)
        {
            var popup = TextPopup();
            if (popup == null)
                return;
            popup.fading = false;
            if (popup.canvasGroup != null)
                popup.canvasGroup.alpha = 1f;
            if (popup.t_text != null)
            {
                popup.t_text.text = message;
                popup.t_text.color = PopupColor;
            }
            if (popup.parent != null)
            {
                popup.parent.transform.position = PopupCenter();
                popup.parent.SetActive(true);
            }
            popup.gameObject.SetActive(true);
        }

        static Vector3 PopupCenter()
        {
            return new Vector3(Screen.width * 0.55f, Screen.height * 0.55f, 0f);
        }

    }

    internal class ChoiceWindowWatcher : MonoBehaviour
    {
        public ChoiceWindowWatcher(IntPtr ptr) : base(ptr) { }

        public ChoiceWindowWatcher() : base(ClassInjector.DerivedConstructorPointer<ChoiceWindowWatcher>())
        {
            ClassInjector.DerivedConstructorBody(this);
        }

        private void OnDisable()
        {
            Finish();
        }

        private void OnDestroy()
        {
            Finish();
        }

        private void Finish()
        {
            if (Utils.TakeChoiceClose(gameObject.GetInstanceID(), out var onClose))
                Utils.RunNextFrame(onClose);
        }
    }
}