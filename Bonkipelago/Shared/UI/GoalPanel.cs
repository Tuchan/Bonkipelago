#if MELONLOADER
using Il2Cpp;
using Il2CppTMPro;
#else
using TMPro;
#endif
using UnityEngine;
using UnityEngine.UI;
using static Bonkipelago.Goals;
using static Bonkipelago.UI.SettingsDialog;

namespace Bonkipelago.UI
{
    internal static class GoalPanel
    {
        const int Width = 480;
        const int Height = 85;
        const int HeaderHeight = 56;
        const int Gap = 10;
        static readonly List<QuickQuestContainer> Rows = new();
        static readonly List<QuickQuestContainer> Details = new();
        static UnlockGoalGrid _unlocks;
        static RectTransform _panel;
        static TMP_Text _goalCount;
        static Transform _goalFill;
        static QuickQuestContainer _template;
        static GameObject _details;
        static Kind _selected;
        static Target[][] _groups;
        const int PageSize = 21;
        static int _page;
        static TMP_Text _pageLabel;
        static Target[] _detailTargets;

        internal static void Initialize(Transform parent)
        {
            if (_panel != null && _panel.parent == parent) return;
            CloseDetails();
            Rows.Clear();
            _template = null;
            _panel = Place(parent, "BonkipelagoGoals", 1, 1, 78, 0);
            _panel.pivot = Vector2.one;
            _panel.sizeDelta = new Vector2(Width, 0);
            _panel.anchoredPosition = new Vector2(-45, -78);
            _panel.gameObject.SetActive(false);
            Network.MenuRefreshPending = true;
        }

        static void CreateHeader()
        {
            var header = Place(_panel, "GoalHeader", 0, 1, 0, HeaderHeight);
            var background = header.gameObject.AddComponent<RawImage>();
            background.color = _template.transform.Find("RawImage").GetComponent<RawImage>().color;
            background.raycastTarget = false;
            CopyImage(_template.transform.Find("Image"), header);

            var title = Label(header, "Title", "Goals", 0.04f, 0.2f, 0, HeaderHeight, 28, _template.t_name.color);
            _goalCount = Label(header, "GoalCount", "", 0.8f, 0.96f, 0, HeaderHeight, 28, Color.white);
            _goalCount.alignment = TextAlignmentOptions.MidlineRight;
            title.font = _goalCount.font = _template.t_name.font;
            title.fontSharedMaterial = _goalCount.fontSharedMaterial = _template.t_name.fontSharedMaterial;

            var track = Place(header, "Progress", 0.21f, 0.79f, (HeaderHeight - 8) / 2, 8);
            var bar = track.gameObject.AddComponent<RawImage>();
            bar.color = Color.black;
            bar.raycastTarget = false;
            var fill = UnityEngine.Object.Instantiate(_template.progress, track, false);
            fill.raycastTarget = false;
            _goalFill = fill.transform;
        }

        static Image CopyImage(Transform source, RectTransform parent)
        {
            var original = source?.GetComponent<Image>();
            if (original == null) return null;
            var rect = Place(parent, source.name, 0, 1, 0, 0);
            FitRow(rect.gameObject);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = original.sprite;
            image.type = original.type;
            image.pixelsPerUnitMultiplier = original.pixelsPerUnitMultiplier;
            image.color = original.color;
            image.raycastTarget = false;
            return image;
        }

        internal static void Refresh()
        {
            if (_panel == null) return;
            _groups = Targets().GroupBy(t => t.Kind).Select(group => group.ToArray()).ToArray();
            _panel.gameObject.SetActive(_groups.Length > 0);
            if (_groups.Length == 0)
            {
                CloseDetails();
                return;
            }
            if (_template == null)
            {
                var quests = Cache.FindObject<QuickQuestsWindow>(true);
                if (quests == null) return;
                quests.TryInit();
                if (quests.containers.Count == 0) return;
                _template = quests.containers[0];
                var shadow = CopyImage(quests.transform.Find("WindowLayers"), _panel);
                if (shadow != null)
                {
                    shadow.rectTransform.sizeDelta = new Vector2(50, 50);
                    shadow.transform.SetAsFirstSibling();
                }
                CreateHeader();
            }
            _panel.sizeDelta = new Vector2(Width, HeaderHeight + _groups.Length * (Height + Gap));
            var completed = _groups.Count(group => group.All(t => t.Complete));
            SetProgress(_goalCount, _goalFill, completed, _groups.Length);
            while (Rows.Count < _groups.Length)
            {
                var index = Rows.Count;
                var row = CreateRow(_panel, 0, index, HeaderHeight + Gap);
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = row.transform.Find("Image")?.GetComponent<Image>();
                button.onClick.AddListener((Action)(() => OpenDetails(_groups[index])));
                Rows.Add(row);
            }
            for (var i = 0; i < Rows.Count; i++)
            {
                var row = Rows[i];
                row.gameObject.SetActive(i < _groups.Length);
                if (i >= _groups.Length) continue;
                var group = _groups[i];
                var hasDetails = group.Length > 1 || (group[0].Kind == Kind.Unlock && group[0].Required > 0)
                    || (group[0].Kind == Kind.Stages && UniqueStageWins)
                    || (group[0].Kind is Kind.Wins or Kind.Rank && group[0].Subject == null && group[0].Required > 0);
                row.GetComponent<Button>().enabled = hasDetails;
                if (group.Length == 1)
                    BindTarget(row, group[0]);
                else
                    BindGroup(row, group);
                if (hasDetails)
                    row.t_name.text += "<pos=74%><color=#FFFFFF>Details ></color>";
            }
            if (_details != null && _details.activeSelf)
            {
                var selected = _groups.FirstOrDefault(group => group[0].Kind == _selected);
                if (selected == null) CloseDetails();
                else BindDetails(DetailTargets(selected));
            }
        }

        static QuickQuestContainer CreateRow(Transform parent, int column, int index, int top = 0)
        {
            var row = UnityEngine.Object.Instantiate(_template, parent, false);
            var rect = row.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.sizeDelta = new Vector2(Width, Height);
            rect.anchoredPosition = new Vector2(column * (Width + Gap), -top - index * (Height + Gap));
            row.gameObject.SetActive(true);
            return row;
        }

        static string Title(Kind kind) => kind switch
        {
            Kind.Unlock => "Unlock Characters",
            Kind.Checks => "Location Checks",
            Kind.Items => "Items Received",
            Kind.Progress => "Combined Progress",
            Kind.Stages => "Stage Wins",
            Kind.Wins => "Character Wins",
            Kind.TierWins => "Wins by Tier",
            Kind.Rank => "Character Ranks",
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        static Texture Icon(Kind kind) => QuestIcons.CachedIcon(kind switch
        {
            Kind.Unlock => "CageKey",
            Kind.Checks => "allQuests",
            Kind.Items => "psd_Chest",
            Kind.Stages => "Challenges1",
            Kind.Wins or Kind.TierWins => "HatCrown",
            Kind.Rank => "Star",
            _ => "XpTome"
        });

        static void BindGroup(QuickQuestContainer row, Target[] group)
        {
            var first = group[0];
            var count = group.Length;
            var same = group.All(t => t.Required == first.Required);
            var description = first.Kind switch
            {
                Kind.Unlock => $"Unlock {count} specific characters",
                Kind.Stages when UniqueStageWins && same => $"Win with {first.Required} different characters per tier",
                Kind.Stages when UniqueStageWins => $"Meet distinct winner targets on {count} tiers",
                Kind.Stages when same => $"Win {Times(first.Required)} on each of {count} tiers",
                Kind.Stages => $"Meet the win targets for {count} tiers",
                Kind.TierWins => $"Meet {count} character and tier targets",
                Kind.Wins when same && WinTierLabel != null => $"{count} characters × {first.Required} on {WinTierLabel}",
                Kind.Wins when WinTierLabel != null => $"{count} characters on {WinTierLabel}",
                Kind.Wins when same => $"Win {Times(first.Required)} with each of {count} characters",
                Kind.Wins => $"Meet win targets for {count} characters",
                Kind.Rank when same => $"Reach rank {first.Required} with {count} characters",
                _ => $"Meet rank targets for {count} characters"
            };
            row.t_name.text = Title(first.Kind);
            row.t_desc.text = description;
            row.icon.texture = Icon(first.Kind);
            SetProgress(row.t_progress, row.progress.transform, group.Count(t => t.Complete), count);
        }

        static string Times(int count) => count switch
        {
            1 => "once",
            2 => "twice",
            _ => $"{count} times"
        };

        static void BindTarget(QuickQuestContainer row, Target target)
        {
            var name = target.Subject;
            Texture icon = null;
            if (name != null && target.Kind == Kind.Stages)
                icon = QuestIcons.CachedIcon(name.Split(' ')[0] + "IconBig");
            else if (name != null && Enum.TryParse<ECharacter>(name, out var character)
                && Data.CharacterData.TryGetValue(character, out var data))
            {
                name = data.GetName();
                icon = data.icon;
            }
            var need = target.Required;
            row.t_name.text = name ?? Title(target.Kind);
            row.icon.texture = icon != null ? icon : Icon(target.Kind);
            row.t_desc.text = need <= 0 ? "Waiting for goal data" : target.Kind switch
            {
                Kind.Unlock when name != null => $"Unlock {name}",
                Kind.Unlock => need == 1 ? "Unlock 1 character" : $"Unlock {need} characters",
                Kind.Checks => $"Complete {target.Percent}% of checks",
                Kind.Items => $"Receive {target.Percent}% of non-trap items",
                Kind.Progress => $"Average {need}% across checks and items",
                Kind.Stages when UniqueStageWins => $"{need} " + (need == 1 ? "winner" : "different winners") + $" on {target.Tier}",
                Kind.Stages => $"Win {Times(need)} on {target.Tier}",
                Kind.Wins when name == null && WinTierLabel != null => $"Any {need} " + (need == 1 ? "character" : "characters") + $" × {WinTarget} on {WinTierLabel}",
                Kind.Wins when name == null => $"Win {Times(WinTarget)} with any {need} " + (need == 1 ? "character" : "characters"),
                Kind.Wins when WinTierLabel != null => $"Win {Times(need)} on {WinTierLabel}",
                Kind.Wins => $"Win {Times(need)} with {name}",
                Kind.TierWins => $"Win {Times(need)} on {target.Tier}",
                Kind.Rank when name == null => $"Reach rank {RankTarget} with any {need} " + (need == 1 ? "character" : "characters"),
                Kind.Rank => $"Reach rank {need} with {name}",
                _ => ""
            };
            SetProgress(row.t_progress, row.progress.transform, target.Current, need, target.Kind == Kind.Progress ? "%" : "");
        }

        static void SetProgress(TMP_Text label, Transform fill, int current, int required, string unit = "")
        {
            var shown = Mathf.Clamp(current, 0, required);
            label.text = required > 0 ? $"{shown}{unit} / {required}{unit}" : "";
            var fraction = required > 0 ? (float)shown / required : 0f;
            fill.localScale = new Vector3(fraction, 1, 1);
        }

        static Target[] DetailTargets(Target[] group)
        {
            var first = group[0];
            if (first.Kind == Kind.Stages && UniqueStageWins && group.Length == 1)
                return StageWinners(first.Subject).ToArray();
            if (first.Kind is Kind.Wins or Kind.Rank && first.Subject == null)
                return ChoiceTargets(first.Kind).ToArray();
            return first.Kind == Kind.Unlock && first.Subject == null
                ? CharacterRoster.Names().Select(CharacterUnlock).ToArray()
                : group;
        }

        static void OpenDetails(Target[] group)
        {
            CloseDetails();
            var targets = DetailTargets(group);
            if (targets.Length == 0) return;
            var first = group[0];
            _selected = first.Kind;
            var title = _selected == Kind.Unlock && first.Subject == null && first.Required < targets.Length
                ? $"Unlock any {first.Required} of {targets.Length} characters"
                : Title(_selected);
            if (_selected == Kind.Unlock)
                _unlocks = new UnlockGoalGrid(targets.Length);
            var visible = Math.Min(targets.Length, PageSize);
            int columns = (visible + 6) / 7;
            int rows = (visible + columns - 1) / columns;
            var footer = targets.Length > PageSize ? 60 : 0;
            var size = _unlocks?.Size ?? new Vector2(columns * (Width + Gap) + 30, rows * (Height + Gap) + 100 + footer);
            var body = CreateFrame("GoalDetails", title, size, CloseDetails, out _details);
            if (body == null)
            {
                CloseDetails();
                return;
            }
            var canvas = _details.transform.parent.GetComponent<RectTransform>().rect;
            var scale = Mathf.Min(1f, (canvas.width - 40) / size.x, (canvas.height - 40) / size.y);
            _details.transform.Find("Window").localScale = Vector3.one * scale;
            if (_unlocks != null)
                _unlocks.Create(body, _template);
            else
            {
                var grid = Place(body, "Targets", 0, 1, 20, rows * (Height + Gap));
                grid.offsetMin += new Vector2(20, 0);
                for (int i = 0; i < visible; i++)
                    Details.Add(CreateRow(grid, i / rows, i % rows));
                if (footer > 0)
                {
                    var top = rows * (Height + Gap) + 20;
                    var color = new Color(0.33f, 0.22f, 0.55f);
                    ActionButton(body, "Previous", "Previous", 0.25f, 0.41f, top, color, () => ChangePage(-1));
                    ActionButton(body, "Next", "Next", 0.59f, 0.75f, top, color, () => ChangePage(1));
                    _pageLabel = Label(body, "Page", "", 0.41f, 0.59f, top, 48, 23, Color.white);
                    _pageLabel.alignment = TextAlignmentOptions.Center;
                }
            }
            BindDetails(targets);
            Show(_details);
            Utils.SelectElement(_details.transform.Find("Window/Header/Header/B_Back").gameObject);
        }

        static void ChangePage(int step)
        {
            var pages = (_detailTargets.Length + PageSize - 1) / PageSize;
            _page = (_page + step + pages) % pages;
            BindDetails(_detailTargets);
        }

        static void BindDetails(Target[] group)
        {
            if (Math.Min(group.Length, PageSize) != (_unlocks?.Count ?? Details.Count))
            {
                CloseDetails();
                return;
            }
            if (_unlocks != null)
                _unlocks.Refresh(group);
            else
            {
                _detailTargets = group;
                if (_pageLabel != null)
                    _pageLabel.text = $"{_page + 1} / {(group.Length + PageSize - 1) / PageSize}";
                for (int i = 0; i < Details.Count; i++)
                {
                    var index = _page * PageSize + i;
                    Details[i].gameObject.SetActive(index < group.Length);
                    if (index < group.Length)
                        BindTarget(Details[i], group[index]);
                }
            }
        }

        static void CloseDetails()
        {
            if (_details != null)
            {
                _details.SetActive(false);
                UnityEngine.Object.Destroy(_details);
                _details = null;
            }
            Details.Clear();
            _page = 0;
            _pageLabel = null;
            _detailTargets = null;
            _unlocks = null;
        }
    }
}
