#if MELONLOADER
using Il2Cpp;
using Il2CppTMPro;
#else
using TMPro;
#endif
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal static class QuestTabs
    {
        internal static string SelectedCharacter;
        private static string _selectedQuestId;
        private static readonly Dictionary<int, QuestDef> _rowQuests = new();

        private const float CellSize = 100f;
        private const float CounterHeight = 32f;
        private const float TabTextPadding = 80f;
        private const int GlobalBatch = 4;
        private const string CharacterRowName = "BonkipelagoCharacterQuest";
        private const string GlobalRowName = "BonkipelagoGlobalQuest";
        private const string ChestRowName = "BonkipelagoChestProgress";
        private const string ChestSeparatorName = "BonkipelagoChestSeparator";

        private static readonly Dictionary<int, WindowQuests> _windows = new();
        private static readonly HashSet<int> _boundRows = new();
        private static bool _perCharacter = true;
        private static Texture _questCheckTexture;
        private static Color _questCheckColor;

        public static void Setup(QuestsWindowNew window)
        {
            if (window == null || !window.gameObject.activeInHierarchy)
                return;
            var groups = Cache.FindChild(window.transform, "WindowLayers/Tabs/ButtonGroups");
            var content = Cache.FindChild(window.transform, "WindowLayers/Content/ScrollRect/Content");
            if (groups == null || content == null)
                return;

            _perCharacter = true;
            _selectedQuestId = null;
            if (Cache.FindChild(groups, "B_PerCharacter") == null || Cache.FindChild(groups, "B_Global") == null)
                BuildTabs(window, groups);

            window.startBtn = Cache.FindChild(groups, "B_PerCharacter").GetComponent<MyButton>();
            RemoveVanillaTabs(groups);
            var navigation = groups.GetComponent<ButtonNavigationSelectionOnly>();
            if (navigation != null)
            {
                var live = new List<MyButtonTabs>();
                for (int i = 0; i < groups.childCount; i++)
                {
                    var tab = groups.GetChild(i).GetComponent<MyButtonTabs>();
                    if (tab != null)
                        live.Add(tab);
                }
                if (live.Count > 0)
                {
                    var array = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<MyButtonTabs>(live.Count);
                    for (int i = 0; i < live.Count; i++)
                        array[i] = live[i];
                    navigation.buttons = array;
                    navigation.current = 0;
                }
            }
            SilenceStockTabs(groups);
            FitTabs(groups);
            Utils.RunNextFrame(() => FitTabs(Cache.FindChild(window.transform, "WindowLayers/Tabs/ButtonGroups")));
            var grid = EnsureGrid(window, content);
            ApplySelection(window, groups, grid);
            Refresh(window);
            Utils.RunNextFrame(() => DropDestroyedButtons(window));
            if (grid == null || grid.childCount == 0)
                Utils.RunNextFrame(() => FillWhenReady(window, 30));
        }

        private static void FillWhenReady(QuestsWindowNew window, int attempts)
        {
            if (window == null || !window.gameObject.activeInHierarchy)
                return;
            var groups = Cache.FindChild(window.transform, "WindowLayers/Tabs/ButtonGroups");
            var content = Cache.FindChild(window.transform, "WindowLayers/Content/ScrollRect/Content");
            if (groups == null || content == null || attempts <= 0)
                return;

            var grid = EnsureGrid(window, content);
            if (grid != null && grid.childCount > 0)
            {
                ApplySelection(window, groups, grid);
                return;
            }
            Utils.RunNextFrame(() => FillWhenReady(window, attempts - 1));
        }

        public static void EnsureGrid(QuestsWindowNew window)
        {
            var content = Cache.FindChild(window.transform, "WindowLayers/Content/ScrollRect/Content");
            if (content == null)
                return;
            EnsureGrid(window, content);
        }

        private static void Refresh(QuestsWindowNew window)
        {
            if (window == null || !window.gameObject.activeInHierarchy)
                return;
            var groups = Cache.FindChild(window.transform, "WindowLayers/Tabs/ButtonGroups");
            var content = Cache.FindChild(window.transform, "WindowLayers/Content/ScrollRect/Content");
            if (groups == null || content == null || Cache.FindChild(groups, "B_PerCharacter") == null)
                return;
            var grid = EnsureGrid(window, content);
            var state = State(window);
            if (!ReferenceEquals(state.QuestSet, GameData.Quests))
            {
                ApplySelection(window, groups, grid);
                Utils.RunNextFrame(() => HideStockRows(window));
                return;
            }
            CacheQuestCheck(window);
            PatchRows(state);
            UpdateChestProgress(window, content);
            UpdateProgress(window, groups, grid);
            ShowSelectedQuest(window, _perCharacter ? state.CharacterGroups : state.GlobalGroups);
            Utils.RunNextFrame(() => HideStockRows(window));
        }

        private static void DropDestroyedButtons(QuestsWindowNew window)
        {
            var buttons = window.allButtons;
            for (int i = buttons.Count - 1; i >= 0; i--)
            {
                if (buttons[i] == null)
                    buttons.RemoveAt(i);
            }
        }

        private static void BuildTabs(QuestsWindowNew window, Transform groups)
        {
            var template = Cache.FindChild(groups, "B_General");
            if (template == null)
            {
                for (int i = 0; i < groups.childCount; i++)
                {
                    if (groups.GetChild(i).GetComponent<MyButtonTabsQuest>() != null)
                    {
                        template = groups.GetChild(i);
                        break;
                    }
                }
            }
            if (template == null && window.tabPrefab != null)
                template = window.tabPrefab.transform;
            if (template == null)
                return;

            var perCharacter = UnityEngine.Object.Instantiate(template.gameObject, groups, false);
            var global = UnityEngine.Object.Instantiate(template.gameObject, groups, false);
            BindTab(window, perCharacter, "B_PerCharacter", "Per Character", true);
            BindTab(window, global, "B_Global", "Global", false);
            _perCharacter = true;
        }

        private static void BindTab(QuestsWindowNew window, GameObject tab, string name, string label, bool perCharacter)
        {
            tab.name = name;
            var text = Cache.FindChild(tab.transform, "Text (TMP)");
            Utils.SetTextAndDisableLocalization(text, label);

            var questTab = tab.GetComponent<MyButtonTabsQuest>();
            if (questTab.unclaimedUi != null)
                questTab.unclaimedUi.SetActive(false);

            var button = tab.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener((UnityAction)(() =>
            {
                _perCharacter = perCharacter;
                questTab.PlaySfx();
                var groups = Cache.FindChild(window.transform, "WindowLayers/Tabs/ButtonGroups");
                var grid = Cache.FindChild(window.transform, "WindowLayers/Content/ScrollRect/Content/BonkipelagoCharacterGrid");
                ApplySelection(window, groups, grid);
                ClearHover(tab);
            }));
        }

        private static void RemoveVanillaTabs(Transform groups)
        {
            var doomed = new List<GameObject>();
            for (int i = 0; i < groups.childCount; i++)
            {
                var child = groups.GetChild(i).gameObject;
                if (child.name != "B_PerCharacter" && child.name != "B_Global")
                    doomed.Add(child);
            }
            foreach (var child in doomed)
                UnityEngine.Object.Destroy(child);
        }

        private static void SilenceStockTabs(Transform groups)
        {
            var navigation = groups.GetComponent<ButtonNavigationSelectionOnly>()
                ?? groups.GetComponentInParent<ButtonNavigationSelectionOnly>();
            if (navigation != null)
                navigation.enabled = false;
            for (int i = 0; i < groups.childCount; i++)
            {
                var button = groups.GetChild(i).GetComponent<Button>();
                if (button == null)
                    continue;
                var onButton = button.GetComponent<ButtonNavigationSelectionOnly>();
                if (onButton != null)
                    onButton.enabled = false;
            }
        }

        private static void ApplySelection(QuestsWindowNew window, Transform groups, Transform grid)
        {
            var perCharacter = Cache.FindChild(groups, "B_PerCharacter").GetComponent<MyButtonTabsQuest>();
            var global = Cache.FindChild(groups, "B_Global").GetComponent<MyButtonTabsQuest>();
            if (_perCharacter)
            {
                perCharacter.Select();
                global.Deselect(perCharacter);
            }
            else
            {
                global.Select();
                perCharacter.Deselect(global);
            }
            if (grid != null)
                grid.gameObject.SetActive(_perCharacter);

            var content = Cache.FindChild(window.transform, "WindowLayers/Content/ScrollRect/Content");
            if (_perCharacter)
                EnsureSelection(grid);
            ShowLists(window, content, true);
            UpdateProgress(window, groups, grid);
            HideStockRows(content);
        }

        private static void FitTabs(Transform groups)
        {
            if (groups == null || !groups.gameObject.activeInHierarchy)
                return;
            for (int i = 0; i < groups.childCount; i++)
                FitTab(groups.GetChild(i));
            LayoutRebuilder.ForceRebuildLayoutImmediate(groups.GetComponent<RectTransform>());
        }

        private static void FitTab(Transform tab)
        {
            var label = Cache.FindChild(tab, "Text (TMP)").GetComponent<TextMeshProUGUI>();
            float width = label.preferredWidth + TabTextPadding;
            var rect = tab.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            var element = tab.GetComponent<LayoutElement>();
            if (element == null)
                element = tab.gameObject.AddComponent<LayoutElement>();
            element.minWidth = width;
            element.preferredWidth = width;
            var fitter = tab.GetComponent<ContentSizeFitter>();
            if (fitter != null)
                fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        }

        private static Transform EnsureGrid(QuestsWindowNew window, Transform content)
        {
            var ui = window.transform.parent.parent;
            EnsureCharacterPortraits(ui);
            var source = Cache.FindChild(ui, "Tabs/Character/W_Character/WindowLayers/Content/ScrollRect/CharacterGrid");
            var existing = Cache.FindChild(content, "BonkipelagoCharacterGrid");
            int ready = source == null ? 0 : CountPortraits(source);
            if (existing != null && ready > 0 && existing.childCount == ready && MatchesRoster(existing))
            {
                existing.SetAsFirstSibling();
                existing.gameObject.SetActive(_perCharacter);
                return existing;
            }
            if (source == null || ready == 0)
                return existing;

            if (existing != null)
            {
                existing.name = "BonkipelagoCharacterGridOld";
                UnityEngine.Object.Destroy(existing.gameObject);
            }

            var gridGo = new GameObject("BonkipelagoCharacterGrid");
            gridGo.transform.SetParent(content, false);
            gridGo.AddComponent<RectTransform>();
            gridGo.transform.SetAsFirstSibling();

            var sourceLayout = source.GetComponent<GridLayoutGroup>();
            var layout = gridGo.AddComponent<GridLayoutGroup>();
            float scale = CellSize / sourceLayout.cellSize.y;
            var fit = FitCells(content, sourceLayout.spacing.x, sourceLayout.spacing.y);
            float cellHeight = CellSize + CounterHeight;
            layout.cellSize = new Vector2(CellSize, cellHeight);
            layout.spacing = fit.spacing;
            layout.startCorner = sourceLayout.startCorner;
            layout.startAxis = sourceLayout.startAxis;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = fit.columns;
            layout.padding = new RectOffset { top = 8, bottom = 8 };

            var sourceFitter = source.GetComponent<ContentSizeFitter>();
            var fitter = gridGo.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = sourceFitter.horizontalFit;
            fitter.verticalFit = sourceFitter.verticalFit;

            var element = gridGo.AddComponent<LayoutElement>();
            element.flexibleWidth = 1f;

            var infoSource = Cache.FindChild(window.transform, "WindowLayers/Tabs/ButtonGroups/B_PerCharacter/Text (TMP)/Info");
            int portraits = 0;
            for (int i = 0; i < source.childCount; i++)
            {
                var child = source.GetChild(i);
                if (!IsPortrait(child))
                    continue;
                var portrait = UnityEngine.Object.Instantiate(child.gameObject, gridGo.transform, false);
                BindPortrait(window, gridGo, portrait, scale, infoSource);
                portraits++;
            }

            int rows = Mathf.Max(1, Mathf.CeilToInt(portraits / (float)fit.columns));
            element.preferredHeight = rows * cellHeight + Mathf.Max(0, rows - 1) * fit.spacing.y + layout.padding.vertical;
            gridGo.SetActive(_perCharacter);
            return gridGo.transform;
        }

        private static void EnsureCharacterPortraits(Transform ui)
        {
            var source = Cache.FindChild(ui, "Tabs/Character/W_Character/WindowLayers/Content/ScrollRect/CharacterGrid");
            if (source != null && CountPortraits(source) > 0)
                return;
            var menu = Cache.FindChild(ui, "Tabs/Character/W_Character").GetComponent<CharacterMenu>();
            menu.TryInit();
        }

        private static int CountPortraits(Transform source)
        {
            int count = 0;
            for (int i = 0; i < source.childCount; i++)
            {
                if (IsPortrait(source.GetChild(i)))
                    count++;
            }
            return count;
        }

        private static bool MatchesRoster(Transform grid)
        {
            for (int i = 0; i < grid.childCount; i++)
            {
                var button = grid.GetChild(i).GetChild(0).GetComponent<MyButtonCharacter>();
                if (!CharacterRoster.Includes(button.characterData.GetInternalName()))
                    return false;
            }
            return true;
        }

        private static bool IsPortrait(Transform child)
        {
            var button = child.GetComponent<MyButtonCharacter>();
            return (child.name == "CharacterPrefabUI" || child.name == "CharacterPrefabUI(Clone)")
                && button != null
                && button.characterData != null
                && CharacterRoster.Includes(button.characterData.GetInternalName());
        }

        private static (int columns, Vector2 spacing) FitCells(Transform content, float spacingX, float spacingY)
        {
            float width = content.GetComponent<RectTransform>().rect.width - content.GetComponent<VerticalLayoutGroup>().padding.horizontal;
            int columns = Mathf.Max(1, Mathf.FloorToInt((width + spacingX) / (CellSize + spacingX)));
            if (columns > 1)
                spacingX = (width - columns * CellSize) / (columns - 1);
            return (columns, new Vector2(spacingX, spacingY));
        }

        private static void ClearHover(GameObject selected)
        {
            selected.GetComponent<MyButton>().StopHover();
            Utils.UnselectElement();
        }

        private static void BindPortrait(QuestsWindowNew window, GameObject grid, GameObject portrait, float scale, Transform infoSource)
        {
            var wrapperGo = new GameObject("CharacterQuestSlot");
            var wrapper = wrapperGo.AddComponent<RectTransform>();
            wrapper.SetParent(grid.transform, false);

            portrait.transform.SetParent(wrapper, false);
            portrait.SetActive(true);
            var card = portrait.GetComponent<RectTransform>();
            card.anchorMin = new Vector2(0f, 1f);
            card.anchorMax = new Vector2(0f, 1f);
            card.pivot = new Vector2(0f, 1f);
            card.sizeDelta = new Vector2(CellSize, CellSize);
            card.anchoredPosition = Vector2.zero;

            var nameField = Cache.FindChild(portrait.transform, "NameField").GetComponent<RectTransform>();
            var image = Cache.FindChild(portrait.transform, "CharacterImage").GetComponent<RectTransform>();
            float sourceNameHeight = nameField.sizeDelta.y;
            float nameHeight = sourceNameHeight * scale;
            nameField.sizeDelta = new Vector2(nameField.sizeDelta.x, nameHeight);
            float width = CellSize - image.offsetMin.x + image.offsetMax.x;
            float bottom = nameHeight - (sourceNameHeight - image.offsetMin.y) * scale;
            image.offsetMin = new Vector2(image.offsetMin.x, bottom);
            image.offsetMax = new Vector2(image.offsetMax.x, bottom + width - CellSize);
            var label = nameField.GetComponentInChildren<TextMeshProUGUI>();
            label.fontSize *= scale;
            label.fontSizeMin *= scale;
            label.fontSizeMax *= scale;

            var info = UnityEngine.Object.Instantiate(infoSource.gameObject, wrapper, false);
            info.name = "QuestProgress";
            FitCounter(info);

            HideUnlockChrome(portrait.transform);

            var characterButton = portrait.GetComponent<MyButtonCharacter>();
            var button = portrait.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener((UnityAction)(() => SelectPortrait(characterButton)));
            characterButton.enabled = false;
        }

        private static void HideUnlockChrome(Transform portrait)
        {
            for (int i = 0; i < portrait.childCount; i++)
            {
                var child = portrait.GetChild(i);
                if (child.name == "UnavailableOverlay"
                    || child.name == "I_Hint"
                    || child.name.StartsWith("RequiresPurchase"))
                    child.gameObject.SetActive(false);
            }
        }

        private static void FitCounter(GameObject info)
        {
            var rect = info.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(0f, CounterHeight);
            rect.anchoredPosition = Vector2.zero;
            rect.localScale = Vector3.one;

            var track = Cache.FindChild(info.transform, "Progress");
            var trackRect = track.GetComponent<RectTransform>();
            trackRect.anchorMin = new Vector2(0f, 0f);
            trackRect.anchorMax = new Vector2(1f, 0f);
            trackRect.pivot = new Vector2(0.5f, 0f);
            trackRect.sizeDelta = new Vector2(0f, 6f);
            trackRect.anchoredPosition = Vector2.zero;

            var progressLabel = Cache.FindChild(info.transform, "T_Progress");
            var labelRect = progressLabel.GetComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(1f, 1f);
            labelRect.offsetMin = new Vector2(0f, 6f);
            labelRect.offsetMax = Vector2.zero;
            var tmp = progressLabel.GetComponent<TextMeshProUGUI>();
            tmp.fontSize = 16f;
            tmp.fontSizeMin = 10f;
            tmp.fontSizeMax = 16f;
            tmp.enableAutoSizing = true;
            tmp.alignment = TextAlignmentOptions.Center;
        }

        private static void EnsureSelection(Transform grid)
        {
            if (grid == null || grid.childCount == 0)
                return;
            if (string.IsNullOrEmpty(SelectedCharacter) || !CharacterRoster.Includes(SelectedCharacter))
            {
                var card = grid.GetChild(0).GetChild(0);
                SelectedCharacter = card.GetComponent<MyButtonCharacter>().characterData.GetInternalName();
            }
            Highlight(grid, SelectedCharacter);
        }

        private static void Highlight(Transform grid, string characterName)
        {
            for (int i = 0; i < grid.childCount; i++)
            {
                var card = grid.GetChild(i).GetChild(0);
                var overlay = Cache.FindChild(card, "CharacterSelectedOverlay");
                if (overlay == null)
                    continue;
                var name = card.GetComponent<MyButtonCharacter>().characterData.GetInternalName();
                bool selected = name == characterName;
                overlay.gameObject.SetActive(selected);
                if (selected)
                    Utils.SelectElement(card.gameObject);
            }
        }

        private static void AssignedProgress(string characterName, out int done, out int total)
        {
            done = 0;
            total = 0;
            foreach (var def in GameData.Quests)
            {
                if (!def.Character || string.IsNullOrEmpty(def.Id) || !def.AssignedTo(characterName))
                    continue;
                total++;
                if (Save.IsCharacterQuestCompleted(characterName, def.Id))
                    done++;
            }
        }

        private static void UpdateProgress(QuestsWindowNew window, Transform groups, Transform grid)
        {
            int done = 0;
            int assignedTotal = 0;
            if (grid != null)
            {
                for (int i = 0; i < grid.childCount; i++)
                {
                    var slot = grid.GetChild(i);
                    var card = slot.GetChild(0);
                    var characterName = card.GetComponent<MyButtonCharacter>().characterData.GetInternalName();
                    AssignedProgress(characterName, out int characterDone, out int characterTotal);
                    done += characterDone;
                    assignedTotal += characterTotal;
                    var progress = Cache.FindChild(slot, "QuestProgress");
                    if (progress != null)
                        SetProgress(progress, characterDone, characterTotal);
                }
            }

            var info = Cache.FindChild(groups, "B_PerCharacter/Text (TMP)/Info");
            SetProgress(info, done, assignedTotal);

            int globalTotal = 0;
            int globalDone = 0;
            foreach (var def in GameData.Quests)
            {
                if (def.Character || string.IsNullOrEmpty(def.Id))
                    continue;
                globalTotal++;
                if (Save.IsQuestCompleted(def.Id))
                    globalDone++;
            }
            SetProgress(Cache.FindChild(groups, "B_Global/Text (TMP)/Info"), globalDone, globalTotal);
            SetProgress(window.t_totalProgress.transform.parent, done + globalDone, assignedTotal + globalTotal);
        }

        private static void SetProgress(Transform root, int done, int total)
        {
            var label = Cache.FindChild(root, "T_Progress");
            var localization = label.GetComponent<LocalizeStringEvent>();
            if (localization != null)
                localization.enabled = false;
            label.GetComponent<TextMeshProUGUI>().text = $"{done} / {total}";

            var bar = Cache.FindChild(root, "Progress/PorgressBar");
            float ratio = total <= 0 ? 0f : Mathf.Clamp01(done / (float)total);
            SetFillRatio(bar.GetComponent<RectTransform>(), ratio);
            bar.GetComponent<RawImage>().color = new Color(1f, 0f, 0f, 1f);
        }

        internal static void Tick()
        {
            foreach (var state in _windows.Values)
                state.Previews.Tick(state.Window != null && state.Window.isActiveAndEnabled);
        }

        internal static void Release(QuestsWindowNew window)
        {
            if (_windows.Remove(window.GetInstanceID(), out var state))
                Reset(state);
        }

        private static WindowQuests State(QuestsWindowNew window)
        {
            int id = window.GetInstanceID();
            if (_windows.TryGetValue(id, out var state))
                return state;
            state = new WindowQuests { Window = window };
            _windows[id] = state;
            return state;
        }

        private static void ShowLists(QuestsWindowNew window, Transform content, bool scanButtons)
        {
            HintCache.EnsureHintsFetched();
            var state = State(window);
            if (!ReferenceEquals(state.QuestSet, GameData.Quests))
                Reset(state);

            EnsureGlobalBuild(window, state);
            if (_perCharacter)
                EnsureCharacterRows(window, content, state);

            UpdateChestProgress(window, content);
            SetListActive(state.CharacterRows, state.CharacterGroups.Count, _perCharacter);
            SetListActive(state.GlobalRows, state.GlobalRows.Count, !_perCharacter);

            if (!_perCharacter)
                LayoutRebuilder.ForceRebuildLayoutImmediate(content.GetComponent<RectTransform>());

            if (scanButtons)
                window.FindAllButtonsInWindow();

            ShowSelectedQuest(window, _perCharacter ? state.CharacterGroups : state.GlobalGroups);
        }

        private static void UpdateChestProgress(QuestsWindowNew window, Transform content)
        {
            var row = Cache.FindChild(content, ChestRowName);
            var separator = Cache.FindChild(content, ChestSeparatorName);
            if (row == null)
            {
                row = CreateQuestRow(window, content, ChestRowName);
                var questButton = row.GetComponent<MyButtonQuest>();
                questButton.enabled = false;
                row.GetComponent<Button>().enabled = false;
                var icon = Cache.FindChild(row, "Content/Icon").GetComponent<RawImage>();
                icon.gameObject.SetActive(true);
                icon.texture = Items.LogoSmallOutlineColorTexture;
                icon.color = Color.white;
                FindNamed(row, "Reward").gameObject.SetActive(false);
                Utils.SetTextAndDisableLocalization(FindNamed(row, "Text (TMP)"), "Archipelago chests opened");
                var bar = FindNamed(row, "ProgressBar").GetComponent<RectTransform>();
                bar.anchorMin = new Vector2(0f, 0f);
                bar.anchorMax = new Vector2(1f, 0f);
                bar.sizeDelta = new Vector2(0f, 8f);
            }
            if (separator == null)
            {
                var spacer = new GameObject(ChestSeparatorName);
                spacer.transform.SetParent(content, false);
                spacer.AddComponent<RectTransform>().sizeDelta = new Vector2(0f, 12f);
                spacer.AddComponent<LayoutElement>().preferredHeight = 6f;
                var line = new GameObject("Line");
                line.transform.SetParent(spacer.transform, false);
                var lineRect = line.AddComponent<RectTransform>();
                lineRect.anchorMin = new Vector2(0f, 0.5f);
                lineRect.anchorMax = new Vector2(1f, 0.5f);
                lineRect.sizeDelta = new Vector2(-24f, 2f);
                lineRect.anchoredPosition = Vector2.zero;
                var lineImage = line.AddComponent<RawImage>();
                lineImage.color = new Color(1f, 1f, 1f, 0.3f);
                lineImage.raycastTarget = false;
                separator = spacer.transform;
            }
            row.SetSiblingIndex(1);
            separator.SetSiblingIndex(2);
            row.gameObject.SetActive(_perCharacter);
            separator.gameObject.SetActive(_perCharacter);
            if (!_perCharacter)
                return;

            ArchipelagoChests.CharacterProgress(SelectedCharacter, out int opened, out int total);
            Utils.SetTextAndDisableLocalization(FindNamed(row, "T_Progress"), $"{opened} / {total}");
            var chestButton = row.GetComponent<MyButtonQuest>();
            chestButton.i_colorBg.color = total > 0 && opened >= total
                ? chestButton.bgColorCompleted : chestButton.bgColorDefault;
            var fill = Cache.FindChild(FindNamed(row, "ProgressBar"), "Progress").GetComponent<RectTransform>();
            SetFillRatio(fill, total == 0 ? 0f : Mathf.Clamp01(opened / (float)total));
        }

        private static void EnsureCharacterRows(QuestsWindowNew window, Transform content, WindowQuests state)
        {
            if (state.Character == SelectedCharacter)
                return;

            state.CharacterGroups.Clear();
            state.CharacterGroups.AddRange(QuestGroup.Collect(GameData.Quests, SelectedCharacter));
            CacheQuestCheck(window);
            while (state.CharacterRows.Count < state.CharacterGroups.Count)
                state.CharacterRows.Add(CreateQuestRow(window, content, CharacterRowName));

            for (int i = 0; i < state.CharacterRows.Count; i++)
            {
                bool show = i < state.CharacterGroups.Count;
                state.CharacterRows[i].gameObject.SetActive(show && _perCharacter);
                if (!show)
                    continue;
                BindGroup(state, state.CharacterRows[i], state.CharacterGroups[i], SelectedCharacter);
            }

            state.Character = SelectedCharacter;
        }

        private static void EnsureGlobalBuild(QuestsWindowNew window, WindowQuests state)
        {
            if (!window.gameObject.activeInHierarchy)
                return;
            if (!state.GlobalCollected)
            {
                state.GlobalGroups.AddRange(QuestGroup.Collect(GameData.Quests, null));
                state.GlobalCollected = true;
            }
            if (state.GlobalBuilt >= state.GlobalGroups.Count || state.GlobalBuildQueued)
                return;
            state.GlobalBuildQueued = true;
            int generation = state.Generation;
            Utils.RunNextFrame(() => BuildGlobalBatch(window, state, generation));
        }

        private static void BuildGlobalBatch(QuestsWindowNew window, WindowQuests state, int generation)
        {
            state.GlobalBuildQueued = false;
            if (generation != state.Generation || window == null || !window.gameObject.activeInHierarchy)
                return;
            var content = Cache.FindChild(window.transform, "WindowLayers/Content/ScrollRect/Content");
            if (content == null || state.GlobalBuilt >= state.GlobalGroups.Count)
                return;

            var layout = content.GetComponent<VerticalLayoutGroup>();
            bool layoutOn = layout != null && layout.enabled;
            if (layout != null)
                layout.enabled = false;

            CacheQuestCheck(window);
            int end = Mathf.Min(state.GlobalBuilt + GlobalBatch, state.GlobalGroups.Count);
            for (int i = state.GlobalBuilt; i < end; i++)
            {
                var row = CreateQuestRow(window, content, GlobalRowName);
                BindGroup(state, row, state.GlobalGroups[i], null);
                row.gameObject.SetActive(!_perCharacter);
                state.GlobalRows.Add(row);
            }
            state.GlobalBuilt = end;

            if (layout != null)
                layout.enabled = layoutOn;
            if (!_perCharacter)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(content.GetComponent<RectTransform>());
                window.FindAllButtonsInWindow();
            }

            if (state.GlobalBuilt < state.GlobalGroups.Count)
                EnsureGlobalBuild(window, state);
        }

        private static void PatchRows(WindowQuests state)
        {
            if (state.CharacterRows.Count == 0 && state.GlobalRows.Count == 0)
                return;
            PatchList(state, state.CharacterRows, state.CharacterGroups, SelectedCharacter);
            PatchList(state, state.GlobalRows, state.GlobalGroups, null);
        }

        private static void PatchList(WindowQuests state, List<Transform> rows, List<QuestGroup> groups, string character)
        {
            int count = Math.Min(rows.Count, groups.Count);
            for (int i = 0; i < count; i++)
            {
                if (rows[i] == null)
                    continue;
                var group = groups[i];
                var previous = group.Current;
                if (group.Count > 1)
                    group.SelectNextIncomplete(character);
                if (previous != group.Current)
                {
                    if (_selectedQuestId == previous.Id)
                        _selectedQuestId = group.Current.Id;
                    DisplayStep(state, rows[i], group, character);
                    continue;
                }
                var def = group.Current;
                var (shown, goal, completed) = Quests.GetProgress(def, character);
                PatchQuestRow(rows[i], shown, goal, completed);
                SetHintMarker(rows[i], def, completed, character);
            }
        }

        private static void BindGroup(WindowQuests state, Transform row, QuestGroup group, string character)
        {
            var questButton = row.GetComponent<MyButtonQuest>();
            questButton.SetInteractable(true);
            QuestControls.BindPages(row, group, (direction, arrow) =>
            {
                group.Move(direction);
                DisplayStep(state, row, group, character);
                SelectRow(questButton, arrow);
            });
            DisplayStep(state, row, group, character);
        }

        private static void DisplayStep(WindowQuests state, Transform row, QuestGroup group, string character)
        {
            var def = group.Current;
            BindQuestClick(row, def);
            QuestControls.UpdatePage(row, group);
            var (shown, goal, completed) = Quests.GetProgress(def, character);
            FillQuestRow(state, row, def, shown, goal, completed);
            SetHintMarker(row, def, completed, character);
        }

        private static Transform CreateQuestRow(QuestsWindowNew window, Transform content, string name)
        {
            var row = UnityEngine.Object.Instantiate(window.questPrefab, content, false);
            row.name = name;
            row.SetActive(false);
            PrepareQuestRow(row.transform);
            return row.transform;
        }

        private static void SetListActive(List<Transform> rows, int count, bool active)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i] != null)
                    rows[i].gameObject.SetActive(active && i < count);
            }
        }

        private static void Reset(WindowQuests state)
        {
            state.Generation++;
            state.Previews.Dispose();
            state.GlobalBuildQueued = false;
            DestroyRows(state.GlobalRows);
            DestroyRows(state.CharacterRows);
            state.GlobalGroups.Clear();
            state.CharacterGroups.Clear();
            state.GlobalBuilt = 0;
            state.GlobalCollected = false;
            state.Character = null;
            state.QuestSet = GameData.Quests;
        }

        private static void DestroyRows(List<Transform> rows)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                if (row == null)
                    continue;
                var questButton = row.GetComponent<MyButtonQuest>();
                if (questButton != null)
                {
                    int id = questButton.GetInstanceID();
                    _rowQuests.Remove(id);
                    _boundRows.Remove(id);
                }
                UnityEngine.Object.Destroy(row.gameObject);
            }
            rows.Clear();
        }

        private static void BindQuestClick(Transform row, QuestDef def)
        {
            var questButton = row.GetComponent<MyButtonQuest>();
            int id = questButton.GetInstanceID();
            _rowQuests[id] = def;
            if (_boundRows.Contains(id))
                return;
            _boundRows.Add(id);
            var button = row.GetComponent<Button>();
            button.enabled = true;
            button.interactable = true;
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener((UnityAction)(() => SelectRow(questButton)));
        }

        internal static bool SelectRow(MyButtonQuest questButton, GameObject focus = null)
        {
            if (!_rowQuests.TryGetValue(questButton.GetInstanceID(), out var def))
                return false;

            var already = _selectedQuestId == def.Id;
            _selectedQuestId = def.Id;
            if (!already)
                questButton.PlaySfx();
            Utils.SelectElement(focus ?? questButton.gameObject);
            ShowQuest(questButton.GetComponentInParent<QuestsWindowNew>(), def);
            return true;
        }

        internal static void SelectPortrait(MyButtonCharacter characterButton)
        {
            var slot = characterButton.transform.parent;
            if (slot.name != "CharacterQuestSlot")
                return;

            var window = characterButton.GetComponentInParent<QuestsWindowNew>();
            var characterName = characterButton.characterData.GetInternalName();
            _selectedQuestId = null;
            if (SelectedCharacter != characterName)
            {
                SelectedCharacter = characterName;
                Highlight(slot.parent, characterName);
                characterButton.PlaySfx();
                Utils.SelectElement(characterButton.gameObject);
                var content = slot.parent.parent;
                var state = State(window);
                EnsureCharacterRows(window, content, state);
                UpdateChestProgress(window, content);
                SetListActive(state.GlobalRows, state.GlobalRows.Count, false);
                window.FindAllButtonsInWindow();
                ShowSelectedQuest(window, state.CharacterGroups);
                HideStockRows(content);
                return;
            }

            ShowCharacter(window, characterName);
        }

        private static void ShowSelectedQuest(QuestsWindowNew window, List<QuestGroup> groups)
        {
            if (!string.IsNullOrEmpty(_selectedQuestId))
            {
                for (int i = 0; i < groups.Count; i++)
                {
                    if (groups[i].Current.Id != _selectedQuestId)
                        continue;
                    ShowQuest(window, groups[i].Current);
                    return;
                }
            }

            if (_perCharacter && !string.IsNullOrEmpty(SelectedCharacter))
                ShowCharacter(window, SelectedCharacter);
            else
                ClearFooter(window);
        }

        private static void ShowQuest(QuestsWindowNew window, QuestDef def)
        {
            string character = def.Character ? SelectedCharacter : null;
            var (shown, goal, completed) = Quests.GetProgress(def, character);
            ShowFooter(window, def, shown, goal, completed, character);
        }

        private static void ShowCharacter(QuestsWindowNew window, string characterName)
        {
            var card = CharacterCard(window, characterName);
            var portrait = Cache.FindChild(card, "CharacterImage").GetComponent<RawImage>();
            var name = Cache.FindChild(card, "NameField").GetComponentInChildren<TextMeshProUGUI>().text;

            int total = 0;
            int started = 0;
            int done = 0;
            foreach (var def in GameData.Quests)
            {
                if (!def.Character || string.IsNullOrEmpty(def.Id) || !def.AssignedTo(characterName))
                    continue;
                total++;
                var (shown, _, completed) = Quests.GetProgress(def, characterName);
                if (completed)
                {
                    done++;
                    continue;
                }
                if (def.All)
                    InteractableObjectives.Counts(def.Kind, out shown, out _);
                if (shown > 0)
                    started++;
            }

            int left = total - done;
            int percentLeft = total <= 0 ? 0 : Mathf.RoundToInt(left * 100f / total);
            string detail = total <= 0
                ? "No quests"
                : done >= total
                    ? "Every quest is done"
                    : $"{percentLeft}% still to do";
            if (started > 0)
                detail += $"  &  {started} in progress";

            var footer = PrepareFooter(window);
            SetFooterText(Cache.FindChild(footer, "Content/T_Description"), name, new Color(0.877f, 0.877f, 0.877f, 1f));
            SetFooterText(Cache.FindChild(footer, "Content/T_Reward"), detail, new Color(0.42f, 0.42f, 0.42f, 1f));
            SetFooterProgress(footer, done, total);
            SetFooterIcon(window, footer, null, portrait.texture);
            Cache.FindChild(footer, "Checkmark (1)/RawImage").gameObject.SetActive(done >= total && total > 0);
        }

        private static Transform CharacterCard(QuestsWindowNew window, string characterName)
        {
            var grid = Cache.FindChild(window.transform, "WindowLayers/Content/ScrollRect/Content/BonkipelagoCharacterGrid");
            for (int i = 0; i < grid.childCount; i++)
            {
                var card = grid.GetChild(i).GetChild(0);
                if (card.GetComponent<MyButtonCharacter>().characterData.GetInternalName() == characterName)
                    return card;
            }

            return grid.GetChild(0).GetChild(0);
        }

        private static void ClearFooter(QuestsWindowNew window)
        {
            var footer = PrepareFooter(window);
            SetFooterText(Cache.FindChild(footer, "Content/T_Description"), "", new Color(0.877f, 0.877f, 0.877f, 1f));
            SetFooterText(Cache.FindChild(footer, "Content/T_Reward"), "", new Color(0.42f, 0.42f, 0.42f, 1f));
            SetFooterProgress(footer, 0, 0);
            SetFooterIcon(window, footer, null);
            Cache.FindChild(footer, "Checkmark (1)/RawImage").gameObject.SetActive(false);
        }

        private static Transform PrepareFooter(QuestsWindowNew window)
        {
            var footerRoot = Cache.FindChild(window.transform, "Footer");
            footerRoot.gameObject.SetActive(true);
            return Cache.FindChild(footerRoot, "Footer");
        }

        private static void SetFooterText(Transform label, string text, Color color)
        {
            Utils.SetTextAndDisableLocalization(label, text);
            label.GetComponent<TextMeshProUGUI>().color = color;
        }

        private static void SetFooterProgress(Transform footer, int done, int total)
        {
            var progress = Cache.FindChild(footer, "Progress/Progress");
            Utils.SetTextAndDisableLocalization(Cache.FindChild(progress, "Text (TMP)"), total <= 0 ? "" : $"{done} / {total}");

            var track = Cache.FindChild(progress, "Bar");
            var trackImage = track.GetComponent<RawImage>();
            if (trackImage == null)
                trackImage = track.gameObject.AddComponent<RawImage>();
            trackImage.color = new Color(0f, 0f, 0f, 0.55f);
            trackImage.raycastTarget = false;

            var fill = Cache.FindChild(track, "Bar").GetComponent<RectTransform>();
            var trackRect = track.GetComponent<RectTransform>();
            fill.anchorMin = new Vector2(0f, 0.5f);
            fill.anchorMax = new Vector2(0f, 0.5f);
            fill.pivot = new Vector2(0f, 0.5f);
            fill.sizeDelta = new Vector2(trackRect.rect.width, trackRect.rect.height);
            fill.anchoredPosition = Vector2.zero;
            float ratio = total <= 0 ? 0f : Mathf.Clamp01(done / (float)total);
            fill.localScale = new Vector3(ratio, 1f, 1f);
            var fillImage = fill.GetComponent<RawImage>();
            fillImage.color = new Color(0.796f, 1f, 0f, 1f);
            fillImage.raycastTarget = false;
            if (fill.childCount > 0)
                fill.GetChild(0).gameObject.SetActive(false);
        }

        private static void ShowFooter(QuestsWindowNew window, QuestDef def, int done, int total, bool completed, string character)
        {
            var footer = PrepareFooter(window);
            var description = Cache.FindChild(footer, "Content/T_Description").GetComponent<TextMeshProUGUI>();
            Utils.SetTextAndDisableLocalization(description.transform, def.Description);
            description.color = new Color(0.877f, 0.877f, 0.877f, 1f);

            var questId = Cache.FindChild(footer, "Content/T_Reward").GetComponent<TextMeshProUGUI>();
            Utils.SetTextAndDisableLocalization(questId.transform, GameData.QuestLocationName(def, character));
            questId.color = new Color(0.42f, 0.42f, 0.42f, 1f);

            SetFooterProgress(footer, done, total);
            SetFooterIcon(window, footer, def);
            Cache.FindChild(footer, "Checkmark (1)/RawImage").gameObject.SetActive(completed);
        }

        private static void SetFooterIcon(QuestsWindowNew window, Transform footer, QuestDef def, Texture portrait = null)
        {
            var slot = Cache.FindChild(footer, "UnlockContainer (2)");
            Cache.FindChild(slot, "BackgroundLocked").gameObject.SetActive(true);
            var icon = Cache.FindChild(slot, "Icon").GetComponent<RawImage>();
            icon.enabled = true;
            icon.GetComponent<Mask>().enabled = false;
            icon.material = null;
            icon.color = Color.white;
            State(window).Previews.Bind(icon, def, portrait, selected: true);
        }

        internal static void RefreshHints()
        {
            foreach (var state in _windows.Values)
            {
                if (state.Window == null || !state.Window.isActiveAndEnabled) continue;
                HintCache.EnsureHintsFetched();
                RefreshListHints(state.CharacterRows, state.CharacterGroups, state.Character);
                RefreshListHints(state.GlobalRows, state.GlobalGroups, null);
            }
        }

        private static void RefreshListHints(List<Transform> rows, List<QuestGroup> groups, string character)
        {
            for (int i = 0; i < Math.Min(rows.Count, groups.Count); i++)
            {
                if (rows[i] == null) continue;
                var def = groups[i].Current;
                SetHintMarker(rows[i], def, Quests.IsCompleted(def, character), character);
            }
        }

        private static void SetHintMarker(Transform row, QuestDef def, bool completed, string character)
        {
            var reward = FindNamed(row, "Reward");
            var marker = Cache.FindChild(reward, "I_Hint");
            var hint = !completed && def.TryLocationId(character, out var locationId)
                ? HintCache.LocationHint(locationId) : null;
            if (string.IsNullOrEmpty(hint))
            {
                if (marker != null) marker.gameObject.SetActive(false);
                return;
            }
            if (marker == null)
            {
                var source = Cache.FindChild(row, "ClaimOverlay/Alert (2)");
                if (source == null || reward == null) return;
                marker = UnityEngine.Object.Instantiate(source.gameObject, reward).transform;
                marker.name = "I_Hint";
                UnityEngine.Object.Destroy(marker.GetComponent<AlertIcon>());
                var animate = marker.gameObject.AddComponent<AnimateUi>();
                animate.rotationAmount = 4f;
                animate.rotationSpeed = 3f;
                animate.scaleAmount = 0.05f;
                animate.scaleSpeed = 6f;
                animate.animateScale = true;
                animate.enabled = true;

                var rect = marker.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(32f, 32f);
                rect.anchoredPosition = new Vector2(-36f, 14f);
                rect.localScale = Vector3.one;

                var image = marker.GetComponent<RawImage>();
                image.raycastTarget = true;
                var tip = marker.gameObject.AddComponent<ToolTipObject>();
                tip.hoverTimeForShow = 0.15f;
            }

            marker.gameObject.SetActive(true);
            marker.SetAsLastSibling();
            marker.GetComponent<ToolTipObject>().text = hint;
        }

        private static void PrepareQuestRow(Transform row)
        {
            DeactivateNamed(row, "T_Price");
            DeactivateNamed(row, "T_Reward");
            DeactivateNamed(row, "T_Text (1)");
            var iconTransform = Cache.FindChild(FindNamed(row, "Reward"), "RawImage");
            iconTransform.gameObject.SetActive(true);
            var icon = iconTransform.GetComponent<RawImage>();
            icon.texture = Items.LogoSmallOutlineColorTexture;
            icon.color = Color.white;
            var button = row.GetComponent<Button>();
            if (button == null)
                button = row.GetComponentInChildren<Button>();
            if (button != null)
                button.onClick = new Button.ButtonClickedEvent();
        }

        private static void CacheQuestCheck(QuestsWindowNew window)
        {
            if (_questCheckTexture != null)
                return;
            var icon = Cache.FindChild(FindNamed(window.questPrefab.transform, "Reward"), "RawImage").GetComponent<RawImage>();
            _questCheckTexture = icon.texture;
            _questCheckColor = icon.color;
        }

        private static void FillQuestRow(WindowQuests state, Transform row, QuestDef def, int done, int total, bool completed)
        {
            Utils.SetTextAndDisableLocalization(FindNamed(row, "Text (TMP)"), def.Description);
            var icon = Cache.FindChild(row, "Content/Icon").GetComponent<RawImage>();
            state.Previews.Bind(icon, def);
            icon.color = Color.white;
            var bar = FindNamed(row, "ProgressBar");
            var barRect = bar.GetComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0f, 0f);
            barRect.anchorMax = new Vector2(1f, 0f);
            barRect.sizeDelta = new Vector2(0f, 8f);
            PatchQuestRow(row, done, total, completed);
        }

        private static void PatchQuestRow(Transform row, int done, int total, bool completed)
        {
            Utils.SetTextAndDisableLocalization(FindNamed(row, "T_Progress"), total <= 0 ? "" : $"{done} / {total}");
            var fill = Cache.FindChild(FindNamed(row, "ProgressBar"), "Progress").GetComponent<RectTransform>();
            float ratio = total <= 0 ? 0f : Mathf.Clamp01(done / (float)total);
            SetFillRatio(fill, ratio);

            var reward = Cache.FindChild(FindNamed(row, "Reward"), "RawImage").GetComponent<RawImage>();
            reward.texture = completed ? _questCheckTexture : Items.LogoSmallOutlineColorTexture;
            reward.color = completed ? _questCheckColor : Color.white;
            var questButton = row.GetComponent<MyButtonQuest>();
            questButton.i_colorBg.color = completed ? questButton.bgColorCompleted : questButton.bgColorDefault;
        }

        private static void SetFillRatio(RectTransform fill, float ratio)
        {
            fill.anchorMin = new Vector2(0f, fill.anchorMin.y);
            fill.anchorMax = new Vector2(1f, fill.anchorMax.y);
            fill.pivot = new Vector2(0f, fill.pivot.y);
            var scale = fill.localScale;
            fill.localScale = new Vector3(ratio, scale.y, scale.z);
        }

        private static void HideStockRows(QuestsWindowNew window)
        {
            if (window == null || !window.gameObject.activeInHierarchy)
                return;
            HideStockRows(Cache.FindChild(window.transform, "WindowLayers/Content/ScrollRect/Content"));
        }

        private static void HideStockRows(Transform content)
        {
            if (content == null)
                return;
            for (int i = 0; i < content.childCount; i++)
            {
                var child = content.GetChild(i).gameObject;
                if (child.name == "BonkipelagoCharacterGrid" || child.name == CharacterRowName || child.name == GlobalRowName || child.name == ChestRowName || child.name == ChestSeparatorName)
                    continue;
                child.SetActive(false);
            }
        }

        private static Transform FindNamed(Transform root, string name)
        {
            return Cache.FindDescendant(root, name);
        }

        private static void DeactivateNamed(Transform root, string name)
        {
            if (root.name == name)
            {
                root.gameObject.SetActive(false);
                return;
            }
            for (int i = 0; i < root.childCount; i++)
                DeactivateNamed(root.GetChild(i), name);
        }

        private sealed class WindowQuests
        {
            public QuestsWindowNew Window;
            public readonly QuestPreviews Previews = new();
            public readonly List<Transform> GlobalRows = new();
            public readonly List<QuestGroup> GlobalGroups = new();
            public readonly List<Transform> CharacterRows = new();
            public readonly List<QuestGroup> CharacterGroups = new();
            public int GlobalBuilt;
            public int Generation;
            public bool GlobalCollected;
            public bool GlobalBuildQueued;
            public string Character;
            public IReadOnlyList<QuestDef> QuestSet;
        }
    }

    [HarmonyPatch(typeof(Selectable), "OnPointerDown")]
    internal static class SelectablePointerDownPatch
    {
        public static void Postfix(Selectable __instance)
        {
            var quest = __instance.GetComponent<MyButtonQuest>();
            if (quest != null)
            {
                QuestTabs.SelectRow(quest);
                return;
            }

            var character = __instance.GetComponent<MyButtonCharacter>();
            if (character != null)
                QuestTabs.SelectPortrait(character);
        }
    }

    [HarmonyPatch(typeof(QuestsWindowNew), "OnQuestButtonHover")]
    internal static class QuestButtonHoverPatch
    {
        public static bool Prefix()
        {
            return false;
        }
    }

    [HarmonyPatch(typeof(QuestsFooter), "OnAchievementHover")]
    internal static class QuestFooterHoverPatch
    {
        public static bool Prefix(QuestsFooter __instance)
        {
            return __instance.GetComponentInParent<QuestsWindowNew>(true) == null;
        }
    }

    [HarmonyPatch(typeof(MyButtonQuest), "OnClick")]
    internal static class MyButtonQuestOnClickPatch
    {
        public static bool Prefix(MyButtonQuest __instance)
        {
            return !QuestTabs.SelectRow(__instance);
        }
    }

    [HarmonyPatch(typeof(ButtonNavigationSelectionOnly), "ButtonPressed")]
    internal static class QuestTabPressPatch
    {
        public static bool Prefix(ButtonNavigationSelectionOnly __instance)
        {
            var window = __instance.GetComponentInParent<QuestsWindowNew>(true);
            if (window == null)
                return true;
            var groups = Cache.FindChild(window.transform, "WindowLayers/Tabs/ButtonGroups");
            return groups == null || Cache.FindChild(groups, "B_PerCharacter") == null;
        }
    }

    [HarmonyPatch(typeof(QuestsWindowNew), "OnTabSelected")]
    internal static class QuestTabSelectedPatch
    {
        public static bool Prefix(QuestsWindowNew __instance, int index)
        {
            var groups = Cache.FindChild(__instance.transform, "WindowLayers/Tabs/ButtonGroups");
            if (groups != null && Cache.FindChild(groups, "B_PerCharacter") != null)
                return false;
            var buttons = __instance.questButtons;
            return buttons != null && index >= 0 && index < buttons.Count;
        }
    }

    [HarmonyPatch(typeof(QuestsWindowNew), "CreateTabs")]
    internal static class QuestsWindowCreateTabsPatch
    {
        public static void Postfix(QuestsWindowNew __instance)
        {
            QuestTabs.Setup(__instance);
        }
    }

    [HarmonyPatch(typeof(QuestsWindowNew), "OnDestroy")]
    internal static class QuestsWindowDestroyPatch
    {
        public static void Prefix(QuestsWindowNew __instance)
        {
            QuestTabs.Release(__instance);
        }
    }

    [HarmonyPatch(typeof(QuestsWindowNew), "OnEnable")]
    internal static class QuestsWindowOnEnablePatch
    {
        public static void Postfix(QuestsWindowNew __instance)
        {
            QuestTabs.Setup(__instance);
        }
    }

}