// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structuring;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

// Additions inside a scope go when it ends, innermost first; additions outside any scope, and blocks already held
// when a scope began, stay.
public sealed class UndoableBlockSetTests
{
    [Fact]
    public void AScopeUndoesOnlyWhatItAdded()
    {
        var set = new UndoableBlockSet();
        Assert.True(set.Add(1));
        var outer = set.Scope();
        Assert.True(set.Add(2));
        Assert.False(set.Add(1));
        using (set.Scope())
        {
            Assert.True(set.Add(3));
            Assert.Equal([1, 2, 3], set.Order());
        }
        Assert.Equal([1, 2], set.Order());
        outer.Dispose();
        outer.Dispose();

        Assert.Equal([1], set.Order());
        Assert.True(set.Add(2));
        Assert.Equal(2, set.Count);
    }

    [Fact]
    public void AnOuterScopeCannotEndBeforeAnInnerOne()
    {
        var set = new UndoableBlockSet();
        var outer = set.Scope();
        using var inner = set.Scope();

        Assert.Throws<InvalidOperationException>(outer.Dispose);
    }

    [Fact]
    public void ItReadsAsASet()
    {
        var set = new UndoableBlockSet();
        set.Add(1);
        set.Add(2);
        var read = set;

        Assert.True(read.Contains(2));
        Assert.True(read.IsProperSubsetOf([1, 2, 3]));
        Assert.True(read.IsProperSupersetOf([1]));
        Assert.True(read.IsSubsetOf([1, 2]));
        Assert.True(read.IsSupersetOf([2]));
        Assert.True(read.Overlaps([2, 5]));
        Assert.True(read.SetEquals([2, 1]));
        var untyped = ((System.Collections.IEnumerable)read).GetEnumerator();
        Assert.True(untyped.MoveNext());
        Assert.Contains((int)untyped.Current, read);
    }
}
