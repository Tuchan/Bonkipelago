namespace Bonkipelago.UI
{
    internal sealed class QuestGroup
    {
        private readonly List<QuestDef> _steps;
        internal int Index { get; private set; }
        internal int Count => _steps.Count;
        internal QuestDef Current => _steps[Index];

        private QuestGroup(IEnumerable<QuestDef> steps, string character)
        {
            _steps = steps.OrderBy(def => def.Count).ToList();
            SelectNextIncomplete(character);
        }

        internal void SelectNextIncomplete(string character)
        {
            Index = 0;
            while (Index < Count - 1 && Quests.IsCompleted(Current, character))
                Index++;
        }

        internal void Move(int direction)
        {
            Index = (Index + direction + Count) % Count;
        }

        internal static IEnumerable<QuestGroup> Collect(IEnumerable<QuestDef> quests, string character)
        {
            return quests.Where(def => !string.IsNullOrEmpty(def.Id)
                    && (character == null ? !def.Character : def.AssignedTo(character)))
                .GroupBy(def => new
                {
                    def.Kind, def.Amount, def.CountMode, def.Rule, def.Live,
                    FixedObjective = def.All || def.Kind == "complete_tier" ? def.Id : null,
                    Enemies = Targets(def.Enemies, def.Enemy),
                    Weapons = Targets(def.Weapons, def.Weapon),
                    Tomes = Targets(def.Tomes, def.Tome),
                    Tiers = Targets(def.Tiers),
                    Rarities = Targets(def.Rarities),
                })
                .Select(group => new QuestGroup(group, character));
        }

        private static string Targets(List<string> values, string single = null)
        {
            return values == null || values.Count == 0 ? single : string.Join("\t", values.OrderBy(x => x, StringComparer.Ordinal));
        }
    }
}
