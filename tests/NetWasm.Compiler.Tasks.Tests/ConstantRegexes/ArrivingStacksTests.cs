// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Tasks.ConstantRegexes;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

public sealed class ArrivingStacksTests
{
    private readonly ArrivingStacks _stacks = new(new Dictionary<int, object?[]> { [8] = [null] });

    [Fact]
    public void StacksThatMeetKeepWhatTheyAgreeOnAndAreTakenOnce()
    {
        _stacks.Add(4, Stack("a", 1));
        _stacks.Add(4, Stack("a", 2));
        _stacks.Add(6, Stack("b"));

        Assert.Equal(["a", null], _stacks.Take(4)!);
        Assert.Null(_stacks.Take(4));
        Assert.Equal(["b"], _stacks.Take(6)!);
        Assert.Equal([null], _stacks.Take(8)!);
    }

    private static ConstantStack Stack(params object?[] values)
    {
        var stack = new ConstantStack();
        stack.Push(values);
        return stack;
    }
}
