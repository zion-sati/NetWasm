// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Tests.Layout;

// The add-only layout maps are read as the collections they implement: in the order their items were added, by any
// reader, the non-generic one included.
public sealed class AddedLayoutsTests
{
    [Fact]
    public void ALayoutMapReadsInTheOrderItsLayoutsWereAdded()
    {
        var layouts = new AddedLayouts<string, int>(StringComparer.Ordinal);
        layouts.Add("b", 2);
        Assert.True(layouts.TryAdd("a", 1));
        Assert.False(layouts.TryAdd("b", 3));

        Assert.Equal([2, 1], layouts.Values);
        Assert.Equal(["b", "a"], layouts.Keys);
        Assert.Equal(
            [new KeyValuePair<string, int>("b", 2), new KeyValuePair<string, int>("a", 1)],
            NonGeneric(layouts));
    }

    [Fact]
    public void ALayoutSetReadsInTheOrderItsLayoutsWereAdded()
    {
        var layouts = new AddedLayoutSet<string>();
        Assert.True(layouts.Add("b"));
        Assert.True(layouts.Add("a"));
        Assert.False(layouts.Add("b"));

        Assert.Equal(2, layouts.Count);
        Assert.Equal(["b", "a"], layouts);
        Assert.Equal(["b", "a"], NonGeneric(layouts));
    }

    // The items as the non-generic enumerator gives them (Cast and the generic readers take the generic one).
    private static List<object> NonGeneric(IEnumerable items)
    {
        var read = new List<object>();
        foreach (var item in items) read.Add(item);
        return read;
    }
}
