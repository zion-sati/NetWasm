// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.FreshObjects;

using static FreshObjectFixtures;
using static ObjectReplacementFixtures;

public sealed class FreshStackTests
{
    private static FreshStack Of(params FreshValue?[] values) => State(values).Stack;

    private static string Text(FreshStack stack) => (FreshObjectState.Empty with { Stack = stack }).Text();

    [Fact]
    public void ValuesComeBackLastFirstAndNothingIsKnownPastThem()
    {
        var one = Of(Zero, null, Number(1)).Pop(out var top);

        Assert.Equal((Number(1), 2), (top, one.Depth));
        Assert.Equal([null, Zero], one.Values);
        var none = one.Pop(out _).Pop(out var last);
        Assert.Equal((Zero, 0), (last, none.Depth));
        Assert.Same(none, none.Pop(out var past));
        Assert.Null(past);
    }

    [Fact]
    public void TheTopIsKeptAndReplacedInPlace()
    {
        var stack = Of(Zero, Number(1), Number(2));

        Assert.Equal("1 7", Text(stack.Top(2, static (place, value) => place == 0 ? Number(7) : value)));
        Assert.Equal("? 1 2", Text(stack.Top(3, static (place, value) => place == 2 ? null : value)));
        Assert.Equal("", Text(stack.Top(0, static (_, value) => value)));
        Assert.Same(stack, stack.Top(3, static (_, value) => value));
        Assert.Throws<ArgumentOutOfRangeException>(() => stack.Top(4, static (_, value) => value));
    }
}
