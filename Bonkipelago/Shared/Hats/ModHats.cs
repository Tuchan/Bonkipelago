#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts._Data.Hats;
using Il2CppAssets.Scripts.Saves___Serialization.SaveFiles.Configs;
#else
using Assets.Scripts._Data.Hats;
using Assets.Scripts.Saves___Serialization.SaveFiles.Configs;
#endif
using HarmonyLib;

namespace Bonkipelago
{
    internal static class ModHats
    {
        private static readonly HatDefinition[] Definitions = { LomsterHat.Definition, RhythmMonkeyHat.Definition };
        private static readonly Dictionary<EHat, BundledHat> ById = new();
        private static readonly Dictionary<string, BundledHat> BySaveKey = new();
        private static bool _preloaded;

        internal static void Preload()
        {
            var data = AlwaysManager.Instance?.dataManager;
            if (data == null || _preloaded)
                return;

            _preloaded = true;
            foreach (var definition in Definitions)
            {
                if (string.IsNullOrWhiteSpace(definition.SaveKey) || BySaveKey.ContainsKey(definition.SaveKey))
                {
                    Log.Error($"Invalid or duplicate hat save key: {definition.SaveKey}");
                    continue;
                }

                try
                {
                    var id = AllocateId(data, definition.PreferredId);
                    var hat = new BundledHat(definition, id);
                    ById.Add(id, hat);
                    BySaveKey.Add(definition.SaveKey, hat);
                    hat.Preload();
                }
                catch (Exception exception)
                {
                    Log.Error($"Could not register {definition.DisplayName}: {exception}");
                }
            }
        }

        private static EHat AllocateId(DataManager data, int preferred)
        {
            for (var candidate = preferred; candidate > 0; candidate--)
            {
                var id = (EHat)candidate;
                if (!Enum.IsDefined(typeof(EHat), id) && !data.hatData.ContainsKey(id) && !ById.ContainsKey(id))
                    return id;
            }

            throw new InvalidOperationException("No custom hat IDs available");
        }

        internal static bool IsAlwaysUnlocked(HatData hat) =>
            hat != null && ById.ContainsKey(hat.eHat);

        internal static bool IsHat(HatData hat, string saveKey) =>
            hat != null && ById.TryGetValue(hat.eHat, out var custom) && custom.Definition.SaveKey == saveKey;

        internal static bool TryGetDisplayName(HatData hat, out string name)
        {
            if (hat != null && ById.TryGetValue(hat.eHat, out var custom))
            {
                name = custom.Definition.DisplayName;
                return true;
            }

            name = null;
            return false;
        }

        [HarmonyPatch(typeof(HatSelection), "CheckInit")]
        private static class AddHatButtons
        {
            private static void Postfix(HatSelection __instance)
            {
                var hats = __instance.availableHats;
                if (hats == null)
                    return;

                foreach (var custom in ById.Values)
                {
                    var hat = custom.Resolve();
                    if (hat != null && !hats.Contains(hat))
                        hats.Add(hat);
                }
            }
        }

        [HarmonyPatch(typeof(DataManager), nameof(DataManager.GetHat))]
        private static class ResolveHat
        {
            private static bool Prefix(EHat __0, ref HatData __result)
            {
                if (!ById.TryGetValue(__0, out var custom))
                    return true;

                __result = custom.Resolve();
                return false;
            }
        }

        [HarmonyPatch(typeof(Preferences), nameof(Preferences.GetCharacterHat))]
        private static class ReadSelection
        {
            private static void Postfix(ECharacter __0, ref EHat __result)
            {
                var key = BonkipelagoSettings.GetEquippedModHat(__0.ToString());
                if (key != null && BySaveKey.TryGetValue(key, out var custom) && custom.Resolve() != null)
                    __result = custom.RuntimeId;
            }
        }

        [HarmonyPatch(typeof(Preferences), nameof(Preferences.SetCharacterHat))]
        private static class WriteSelection
        {
            private static bool Prefix(ECharacter __0, EHat __1)
            {
                var isCustom = ById.TryGetValue(__1, out var custom);
                BonkipelagoSettings.SetEquippedModHat(__0.ToString(), custom?.Definition.SaveKey);
                return !isCustom;
            }
        }
    }
}
