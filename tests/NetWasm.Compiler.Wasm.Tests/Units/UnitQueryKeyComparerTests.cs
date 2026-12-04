// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class UnitQueryKeyComparerTests
{
    // Queries are the same when their kinds are and their keys have the same text, whichever string instances hold it.
    [Fact]
    public void QueriesCompareByKindAndKeyText()
    {
        var comparer = UnitQueryKeyComparer.Instance;
        var key = "type:" + string.Concat(Enumerable.Repeat("System.Collections.Generic.List`1", 4));
        var copy = new string(key.AsSpan());

        Assert.NotSame(key, copy);
        Assert.True(comparer.Equals((UnitQueryKind.ObjectLayout, key), (UnitQueryKind.ObjectLayout, copy)));
        Assert.Equal(comparer.GetHashCode((UnitQueryKind.ObjectLayout, key)),
            comparer.GetHashCode((UnitQueryKind.ObjectLayout, copy)));
        Assert.False(comparer.Equals((UnitQueryKind.ObjectLayout, key), (UnitQueryKind.ObjectLayoutLookup, key)));
        Assert.NotEqual(comparer.GetHashCode((UnitQueryKind.ObjectLayout, key)),
            comparer.GetHashCode((UnitQueryKind.ObjectLayoutLookup, key)));
        Assert.False(comparer.Equals((UnitQueryKind.ObjectLayout, key), (UnitQueryKind.ObjectLayout, key + "x")));
        Assert.False(comparer.Equals((UnitQueryKind.ObjectLayout, key), (UnitQueryKind.ObjectLayout, null!)));
        Assert.True(comparer.Equals((UnitQueryKind.ObjectLayout, null!), (UnitQueryKind.ObjectLayout, null!)));
        Assert.Equal(comparer.GetHashCode((UnitQueryKind.ObjectLayout, "")),
            comparer.GetHashCode((UnitQueryKind.ObjectLayout, null!)));
    }
}
