// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Tasks.ConstantRegexes;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

public sealed class ConstantStackTests
{
    private readonly ConstantStack _stack = new();

    [Fact]
    public void KeepsConstantsInOrder()
    {
        _stack.Push(["text"]);
        _stack.Push([null, 3]);
        _stack.Push([]);

        Assert.Equal(3, _stack.Peek());
        Assert.Equal([null, 3], _stack.Pop(2));
        Assert.Equal("text", _stack.Peek());
        Assert.Equal(1, _stack.Count);
    }

    // A body that takes more than it left is not valid; what it takes is unknown.
    [Fact]
    public void WhatWasNeverPushedIsUnknown()
    {
        Assert.Null(_stack.Peek());

        _stack.Push([1]);

        Assert.Equal([null, 1], _stack.Pop(2));
        Assert.Equal(0, _stack.Count);
    }

    [Fact]
    public void KeepsAConstantBothPathsLeave()
    {
        _stack.Push(["same", 1]);

        _stack.Merge(["same", 2]);

        Assert.Equal(["same", null], _stack.Save());
        Assert.Throws<BadImageFormatException>(() => _stack.Merge([]));

        _stack.Restore([4]);

        Assert.Equal([4], _stack.Save());
    }
}
