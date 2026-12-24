using System;
using System.Linq;
using SodExtender;
using static SodOffline.Assert;

/// <summary>extender/SodExtender/Pure/LoadOrder.cs</summary>
public static class LoadOrderTests
{
    private static string Move(string list, int from, int to) => string.Concat(LoadOrder.Move(list.ToList(), from, to));

    public static void TestMoveKeepsTheRest()
    {
        Equal("bacd", Move("abcd", 1, 0));
        Equal("bacd", Move("abcd", 0, 1));
        Equal("dabc", Move("abcd", 3, 0)); // over mods without code, which the window does not show
        Equal("abcd", Move("abcd", 2, 2));
    }

    public static void TestMoveOutsideTheList()
    {
        Throws<ArgumentOutOfRangeException>(() => LoadOrder.Move(new[] { 1 }, 1, 0));
        Throws<ArgumentOutOfRangeException>(() => LoadOrder.Move(new[] { 1 }, 0, -1));
    }

    public static void TestNumbersGrow()
    {
        Equal("100,101,105", string.Join(",", LoadOrder.Numbers(new[] { 101, 100, 105 })));
        Equal("0,1,2,3", string.Join(",", LoadOrder.Numbers(new[] { 0, 0, 0, 1 }))); // equal numbers have no fixed order
        Equal("", string.Join(",", LoadOrder.Numbers(Array.Empty<int>())));
    }
}
