using System;
using System.Collections.Generic;
using System.Linq;

// PURE FILE: no game, Unity, BepInEx or Harmony types. Also compiled into the offline tests.
namespace SodExtender
{
    /// <summary>The game gives every mod a number and loads the smaller one first.</summary>
    public static class LoadOrder
    {
        /// <summary>Moves one item of the list to the place of another. The rest keeps its order.</summary>
        public static List<T> Move<T>(IReadOnlyList<T> list, int from, int to)
        {
            if (from < 0 || from >= list.Count) throw new ArgumentOutOfRangeException(nameof(from));
            if (to < 0 || to >= list.Count) throw new ArgumentOutOfRangeException(nameof(to));
            var result = list.ToList();
            var item = result[from];
            result.RemoveAt(from);
            result.Insert(to, item);
            return result;
        }

        /// <summary>Numbers for a list in its new order: the same numbers sorted, and two equal ones become different.</summary>
        public static List<int> Numbers(IEnumerable<int> current)
        {
            var result = current.OrderBy(n => n).ToList();
            for (var i = 1; i < result.Count; i++)
                if (result[i] <= result[i - 1]) result[i] = result[i - 1] + 1;
            return result;
        }
    }
}
