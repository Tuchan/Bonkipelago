#if MELONLOADER
using Il2Cpp;
using Il2CppTMPro;
#else
using TMPro;
#endif
using UnityEngine;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.Models;
using System.Threading.Tasks;
using Random = UnityEngine.Random;

namespace Bonkipelago.UI
{
    internal static class Funfacts
    {
        static ArchipelagoSession _session;
        static Task<NetworkItem[]> _scout;
        static readonly List<NetworkItem> _candidates = new();
        static TextMeshProUGUI _label;
        static string _previousText, _hintText;
        static long _hintLocation;
        static bool _requested, _rolled;

        internal static void Tick()
        {
            var session = Network.session;
            var allowedSession = RoomRules.AllowsMenuHints ? session : null;
            if (!ReferenceEquals(_session, allowedSession))
            {
                RestoreFact();
                _session = allowedSession;
                _scout = null;
                _candidates.Clear();
                _requested = false;
                _rolled = false;
            }

            if (_hintText != null && SessionCache.IsChecked(_hintLocation))
                RestoreFact();
            if (_session == null || _label == null || !_label.gameObject.activeInHierarchy)
                return;

            if (!_requested)
            {
                var locations = session.Locations.AllMissingLocations.ToArray();
                _requested = true;
                if (locations.Length > 0)
                {
                    _scout = LocationScouts.GetAsync(session, locations);
                }
            }
            if (_scout != null && _scout.IsCompleted)
            {
                if (_scout.Status == TaskStatus.RanToCompletion)
                    _candidates.AddRange(_scout.Result.Where(item => (item.Flags & ItemFlags.Advancement) != 0
                        && item.Player != Network.currentLogin.Slot && session.Players.GetPlayerInfo(item.Player) != null));
                else if (_scout.IsFaulted)
                    Log.Msg("Fun fact scouting unavailable: " + _scout.Exception.GetBaseException().Message);
                _scout = null;
            }

            if (_rolled || _scout != null) return;
            _rolled = true;
            if (Random.Range(0, 100) != 0) return;
            _candidates.RemoveAll(item => SessionCache.IsChecked(item.Location));
            if (_candidates.Count == 0) return;
            var chosen = _candidates[Random.Range(0, _candidates.Count)];
            var recipient = session.Players.GetPlayerInfo(chosen.Player);
            var who = session.Players.GetPlayerAlias(chosen.Player) ?? recipient.Name;
            _previousText = _label.text;
            var player = PlainText(who);
            var item = PlainText(HumanItem(session.Items.GetItemName(chosen.Item, recipient.Game), recipient.Game));
            var location = PlainText(HumanLocation(session.Locations.GetLocationNameFromId(chosen.Location)));
            _hintText = Random.Range(0, 5) switch
            {
                0 => $"{player}: my {item} is stuck behind your {location}, can you get that please?",
                1 => $"totally unrelated but {player}'s {item} is in your {location}",
                2 => $"{player} called. something about {item} and your {location}",
                3 => $"your {location} has {player}'s progression. no pressure.",
                _ => $"i'm NOT gonna hint... but {player} might appreciate {location}"
            };
            _label.text = _hintText;
            _hintLocation = chosen.Location;
        }

        static void RestoreFact()
        {
            if (_hintText != null && _label != null && _label.text == _hintText)
                _label.text = _previousText;
            _hintText = _previousText = null;
        }

        static string PlainText(string value)
        {
            return (value ?? "?").Replace("<", "‹").Replace(">", "›");
        }

        internal static string HumanItem(string name, string game)
        {
            if (game != "Megabonk" || string.IsNullOrEmpty(name)) return name;
            foreach (var prefix in new[] { "Character - ", "Weapon - ", "Map - ", "Shop - ", "Progressive Tier - " })
                if (name.StartsWith(prefix, StringComparison.Ordinal)) return name.Substring(prefix.Length);
            return name;
        }

        internal static string HumanLocation(string name)
        {
            if (string.IsNullOrEmpty(name)) return "mystery check";
            var parts = name.Split(new[] { " - " }, StringSplitOptions.None);
            if (parts.Length == 2 && parts[0].StartsWith("AP Chest ", StringComparison.Ordinal))
                return parts[1] + " AP chest #" + parts[0].Substring("AP Chest ".Length);
            if (parts.Length == 2 && parts[0].StartsWith("Chest ", StringComparison.Ordinal))
                return parts[1] + " chest #" + parts[0].Substring("Chest ".Length);
            if (parts.Length == 3 && parts[0] == "Quest")
                return parts[1] + (parts[2] == "Global" ? " quest" : " quest as " + parts[2]);
            if (name.StartsWith("Shop ", StringComparison.Ordinal)) return "shop unlock #" + name.Substring(5);
            return name;
        }

        public static void Initialize()
        {
            RestoreFact();
            if (!Cache.IsGameObjectActive("UI/Tabs/Menu")) return;
            var funfact = Cache.GetGameObject("UI/Tabs/Menu/Logo/Funfact");
            if (funfact == null) return;
            var funfactScript = Cache.GetComponent<Funfact>(funfact);
            if (funfactScript == null) return;
            var newFacts = new List<string> {
                "i love il2cpp", "StartSlide.ogg? hmmm...", "thank you for playing <3", "Archipelagoing my mega until I bonk", "Megachad approved", "get pelabonked", "Archipelegamegabonk", "Just one more check", "hi chat", "hey, it's me, it's bonkity", "who up mega-ing their bonk?", "She bonks on my mega until I BK", "Bonk if you're mega", "Bonkos binted?", "BONK BONK BONK", "i'm NOT gonna hint...", "no more hints", "can you please hint...", "November 21 2026, the death of the #megabonk thread", "did you mean 'Megabonk'? (67% sure)", "i hope that's a legally obtained version", "this line was a check", "secured by potato anticheat", "also try vampire survivors!", "john megabonk approved", "you're not BK'd, you're just not trying hard enough", "surely you wont just send filler this time", "bonking is better with friends", "goaling is the new meta", "why are you reading this? are you BK'd?", "Thanks for the traps!", "something something archipelago", "crazy", "spanish or banish", "Who needs a tracker when you have instinct?", "*insert witty remark here*", "when in doubt, bonk", "screw logic, I bonk", "Archipelago = Mega x Bonk<sup><b><size=150%>2</b></sup>", "<voffset=-4em><size=500%>BONK</size>", "<sprite=14>", "please farm more <sprite=10>", "please open more <sprite=13>", "Never gonna bonk you up", "Wait, I've been going for the wrong check?", "need checks, will bonk", "Time to bonk, man", "Now with additional bonk", "bonking, but at what cost...", "First we MEGA, then we BONK!"
            };
            if (funfactScript.facts != null)
            {
                funfactScript.facts = funfactScript.facts.Concat(newFacts).Distinct().ToArray();
            }

            var textMeshProUGUI = Cache.GetComponent<TextMeshProUGUI>(funfact);
            if (textMeshProUGUI == null) return;
            _label = textMeshProUGUI;
            _rolled = false;
            textMeshProUGUI.text = newFacts[Random.Range(0, newFacts.Count)];
        }
    }
}
