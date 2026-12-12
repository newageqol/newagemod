using System;
using System.Collections.Generic;

namespace NewAgeQoL
{
    internal static partial class CraftCalc
    {
        private sealed class Plot
        {
            internal readonly HashSet<int> Roots = new HashSet<int>();
            internal readonly Dictionary<int, long> Want = new Dictionary<int, long>();
            internal readonly Dictionary<int, long> Made = new Dictionary<int, long>();
            internal readonly Dictionary<int, Dictionary<int, long>> Kids = new Dictionary<int, Dictionary<int, long>>();

            internal void Kid(int parent, int child, long count)
            {
                Dictionary<int, long> kids;
                if (!Kids.TryGetValue(parent, out kids)) Kids[parent] = kids = new Dictionary<int, long>();
                Add(kids, child, count);
            }

            internal bool Part(int id) => Want.ContainsKey(id) && !Roots.Contains(id);

            internal long Runs(int id)
            {
                long runs;
                return Made.TryGetValue(id, out runs) ? runs : 0;
            }
        }

        private sealed class Spec
        {
            internal int Id;
            internal long Total;
            internal long Here;
            internal int Depth;
            internal bool Apart;
            internal Plot Tree;
        }

        private static void Branch(Plot tree, Dictionary<int, long> drops, List<Spec> specs)
        {
            var top = new Dictionary<int, long>();
            foreach (int root in tree.Roots)
            {
                Dictionary<int, long> kids;
                if (!tree.Kids.TryGetValue(root, out kids)) continue;
                foreach (var pair in kids)
                    if (!tree.Roots.Contains(pair.Key)) Add(top, pair.Key, pair.Value);
            }
            Level(tree, drops, top, 0, new HashSet<int>(), specs);
        }

        private static long Total(Plot tree, Dictionary<int, long> drops, int id)
        {
            long count;
            if (tree.Part(id)) return tree.Want[id];
            return drops.TryGetValue(id, out count) ? count : 0;
        }

        private static void Level(Plot tree, Dictionary<int, long> drops, Dictionary<int, long> here, int depth, HashSet<int> shown, List<Spec> specs)
        {
            var order = new List<int>(here.Keys);
            order.Sort((a, b) =>
            {
                int byPart = tree.Part(a).CompareTo(tree.Part(b));
                if (byPart != 0) return byPart;
                int byFull = (Mine(a) >= Total(tree, drops, a)).CompareTo(Mine(b) >= Total(tree, drops, b));
                return byFull != 0 ? byFull : string.Compare(RecipeData.ThingName(a), RecipeData.ThingName(b), StringComparison.CurrentCultureIgnoreCase);
            });
            foreach (int id in order)
            {
                long total = Total(tree, drops, id);
                if (total <= 0) continue;
                bool part = tree.Part(id);
                if (!DropIds.Contains(id)) DropIds.Add(id);
                specs.Add(new Spec { Id = id, Total = total, Here = here[id], Depth = depth, Apart = part && depth == 0 && specs.Count > 0, Tree = part ? tree : null });
                Dictionary<int, long> kids;
                if (part && depth < 5 && shown.Add(id) && tree.Kids.TryGetValue(id, out kids) && kids.Count > 0)
                    Level(tree, drops, kids, depth + 1, shown, specs);
            }
        }

        private static string PartNote(int id, long total, long here, Plot tree, out bool warn)
        {
            warn = false;
            var notes = new List<string>();
            if (tree != null)
            {
                var recipe = Owned(id);
                if (recipe != null)
                {
                    string prof = RecipeData.Profession(recipe.Profession);
                    int craft = Trades.Craft;
                    if (craft != 0 && recipe.Profession != craft)
                    {
                        warn = tree.Runs(id) > 0;
                        notes.Add(global::NewAgeQoL.Lang.F("крафт: {0} — не твоя профессия", prof));
                    }
                    else notes.Add(global::NewAgeQoL.Lang.F("крафт: {0}", prof));
                    if (tree.Runs(id) > 0 && Mine(recipe.Id) <= 0)
                    {
                        warn = true;
                        notes.Add(global::NewAgeQoL.Lang.T("нет рецепта"));
                    }
                    int level = Trades.PointsOf(recipe.Profession);
                    if (tree.Runs(id) > 0 && level >= 0 && level < recipe.Skill)
                    {
                        warn = true;
                        notes.Add(global::NewAgeQoL.Lang.F("нужно {0}, у тебя {1}", recipe.Skill, level));
                    }
                }
            }
            if (here != total) notes.Add(global::NewAgeQoL.Lang.F("сюда {0}", here));
            return string.Join(" · ", notes.ToArray());
        }
    }
}
