// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.FieldAccessors;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Inlining.Expansion;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Expansion;

public sealed class AccessorCallExpanderTests
{
    private static readonly CliTypeIdentity Box = CliTypeIdentity.Named(Assembly, "Fixture", "Box", isValueType: false);
    private static readonly CilInstruction Access = I(1, CilOperation.LoadField, new CilOperand.Entity(new(Assembly, 0x04000001))) with { CallSite = 3 };

    private readonly Inner _inner = new();

    [Theory]
    [InlineData(nameof(CilOperation.Call))]
    [InlineData(nameof(CilOperation.CallVirtual))]
    public void TheAccessTakesTheCallsPlaceAndNoLocal(string operation)
    {
        var caller = Calling(Enum.Parse<CilOperation>(operation));
        var output = new InliningOutput(caller.Body);
        var plan = Plan(Instance(Method("get_Value", 0, false), Box), Body([], [I(0, CilOperation.Return)]));

        Assert.Equal(new CallExpansion(1, null, 0), Expander(Access).Expand(caller, 1, plan, output));

        Assert.Equal(1, output.Instructions.Count);
        var (written, remaps) = output.Instructions[0];
        var call = caller.Body.Instructions[1];
        Assert.True(remaps);
        Assert.Equal((Access.Operation, Access.Operand, call.Offset, call.SourceOffset), (written.Operation, written.Operand, written.Offset, written.SourceOffset));
        Assert.Equal(CallSites.Inlined(call.CallSite, 3), written.CallSite);
        Assert.Equal(plan.Method.CanonicalName, written.InlinedFrom!.Method);
        Assert.Equal("Outer", written.InlinedFrom.Outer!.Method);
        Assert.Empty(output.Locals);
        Assert.Equal(0, _inner.Calls);
    }

    // A constructor's object, a value's address, and any other method.
    [Theory]
    [InlineData(nameof(CilOperation.NewObject), false, true)]
    [InlineData(nameof(CilOperation.Call), true, true)]
    [InlineData(nameof(CilOperation.Call), false, false)]
    public void AnyOtherCallIsExpandedAsBefore(string operation, bool value, bool accessor)
    {
        var caller = Calling(Enum.Parse<CilOperation>(operation));
        var output = new InliningOutput(caller.Body);
        var plan = Plan(Instance(Method("Callee", 0, false), value ? Point : Box), Body([], [I(0, CilOperation.Return)]));

        Assert.Equal(Inner.Answer, Expander(accessor ? Access : null).Expand(caller, 1, plan, output));

        Assert.Equal(1, _inner.Calls);
        Assert.Equal(0, output.Instructions.Count);
    }

    [Fact]
    public void ItNeedsItsInputs()
    {
        var caller = Calling(CilOperation.Call);
        var plan = Plan(Instance(Method("Callee", 0, false), Box), Body([], [I(0, CilOperation.Return)]));
        Assert.Throws<ArgumentNullException>(() => Expander(Access).Expand(null!, 1, plan, new(caller.Body)));
        Assert.Throws<ArgumentNullException>(() => Expander(Access).Expand(caller, 1, null!, new(caller.Body)));
        Assert.Throws<ArgumentNullException>(() => Expander(Access).Expand(caller, 1, plan, null!));
    }

    private AccessorCallExpander Expander(CilInstruction? access) => new(new Accessors(access), _inner);

    // ldnull; the call; ret
    private static InliningCaller Calling(CilOperation operation) => Caller(Producers(Body([],
        [I(0, CilOperation.LoadNull), I(1, operation) with { OriginalOffset = 40, CallSite = 5, InlinedFrom = new("Outer", null) }, I(2, CilOperation.Return)]),
        [], [CliValueKind.ManagedReference], [CliValueKind.I4]));

    private sealed class Accessors(CilInstruction? access) : IFieldAccessorReader
    {
        public CilInstruction? Read(MethodInstanceModel method, CilMethodBody body) => access;
    }

    private sealed class Inner : ICallExpander
    {
        internal static readonly CallExpansion Answer = new(7, 8, 9);

        internal int Calls { get; private set; }

        public CallExpansion? Expand(InliningCaller caller, int call, ManagedInliningPlan plan, InliningOutput output)
        {
            Calls++;
            return Answer;
        }
    }
}
