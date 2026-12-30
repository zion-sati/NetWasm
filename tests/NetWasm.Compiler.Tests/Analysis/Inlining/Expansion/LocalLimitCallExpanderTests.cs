// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Inlining.Expansion;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Expansion;

public sealed class LocalLimitCallExpanderTests
{
    // The caller's locals, the callee's argument and its two locals, and one for a constructor's object.
    [Theory]
    [InlineData(LocalLimitCallExpander.MaximumLocals - 4, true)]
    [InlineData(LocalLimitCallExpander.MaximumLocals - 3, false)]
    public void ACallThatWouldBringTooManyLocalsStays(int locals, bool expands)
    {
        var caller = Calling(locals);
        var plan = Plan(Instance("Callee", true, Integer), Body([Integer, Integer], [I(0, CilOperation.Return)]));

        Assert.Equal(expands ? Inner.Answer : null, new LocalLimitCallExpander(new Inner()).Expand(caller, 0, plan, new(caller.Body)));
    }

    [Fact]
    public void ItNeedsItsInputs()
    {
        var caller = Calling(1);
        var plan = Plan(Instance("Callee", true), Body([], [I(0, CilOperation.Return)]));
        var expander = new LocalLimitCallExpander(new Inner());
        Assert.Throws<ArgumentNullException>(() => expander.Expand(null!, 0, plan, new(caller.Body)));
        Assert.Throws<ArgumentNullException>(() => expander.Expand(caller, 0, null!, new(caller.Body)));
        Assert.Throws<ArgumentNullException>(() => expander.Expand(caller, 0, plan, null!));
    }

    private static InliningCaller Calling(int locals) =>
        Caller(Producers(Body([.. Enumerable.Repeat(Integer, locals)], [I(0, CilOperation.Call), I(1, CilOperation.Return)]), [], []));

    private sealed class Inner : ICallExpander
    {
        internal static readonly CallExpansion Answer = new(0, null, 1);

        public CallExpansion? Expand(InliningCaller caller, int call, ManagedInliningPlan plan, InliningOutput output) => Answer;
    }
}
