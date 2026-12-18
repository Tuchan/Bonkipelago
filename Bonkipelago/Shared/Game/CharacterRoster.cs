using Newtonsoft.Json.Linq;

namespace Bonkipelago
{
    internal static class CharacterRoster
    {
        static HashSet<string> _enabled;

        internal static void Configure(object characters)
        {
            _enabled = characters == null ? null : JArray.FromObject(characters).Values<string>().ToHashSet();
        }

        internal static bool Includes(string name)
        {
            return _enabled == null || _enabled.Contains(name);
        }

        internal static IEnumerable<string> Names()
        {
            Data.Initialize();
            foreach (var id in Data.CharacterData.Keys)
            {
                var name = id.ToString();
                if (Includes(name))
                    yield return name;
            }
        }
    }
}
