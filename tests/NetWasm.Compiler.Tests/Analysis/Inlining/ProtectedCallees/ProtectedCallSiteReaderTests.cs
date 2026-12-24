// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.ProtectedCallees;

// A call of a method with one int parameter at offset 1.
public sealed class ProtectedCallSiteReaderTests
{
    private static readonly ManagedInliningPlan Callee = Plan(Instance("Callee", true, Integer), Body([], [I(0, CilOperation.Return)]));
    private static readonly CliTypeIdentity Address = CliTypeIdentity.ManagedByReference(Integer);
    private readonly HeldTypes _types = new();

    // Nothing below the argument: no type is asked for.
    [Fact]
    public void ACallThatHoldsNothingNeedsNoTypes()
    {
        Assert.Empty(Read(Calling([CliValueKind.I4]))!.Held);
        Assert.Equal(0, _types.Asked);
    }

    [Fact]
    public void TheValuesBelowTheArgumentsAreHeld()
    {
        _types.Before = [Point, Other, Integer];

        Assert.Equal([Point, Other], Read(Calling([CliValueKind.ValueType, CliValueKind.ValueType, CliValueKind.I4]))!.Held);
    }

    // ldc; ldloc; ldc; call Callee(int): the first two wait. The one a branch may bring is not known.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhatPushedTheHeldValuesIsNoted(bool joins)
    {
        _types.Before = [Integer, Integer, Integer];
        CilInstruction[] code =
        [
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(1, CilOperation.LoadLocal, Local(0)),
            I(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)), I(3, CilOperation.Call), I(4, CilOperation.Return),
            I(5, CilOperation.Branch, new CilOperand.BranchTarget(joins ? 1 : 4)),
        ];
        const CliValueKind number = CliValueKind.I4;
        var caller = Caller(Producers(Body([Integer], code), [], [number], [number, number], [number, number, number], [], [number]));

        var site = new ProtectedCallSiteReader(_types).Read(caller, 3, Callee)!;

        Assert.Equal(joins ? [code[1]] : [code[0], code[1]], site.Producers);
    }

    public static TheoryData<CliTypeIdentity?[]?> Unheld() => new() { (CliTypeIdentity?[]?)null, (CliTypeIdentity?[])[null, Integer], (CliTypeIdentity?[])[Address, Integer] };

    // A body that cannot be followed, a value of unknown type and a managed address.
    [Theory]
    [MemberData(nameof(Unheld))]
    public void AValueNoLocalCanHoldKeepsTheCall(CliTypeIdentity?[]? types)
    {
        _types.Before = types is null ? null : [.. types];

        Assert.Null(Read(Calling([CliValueKind.I4, CliValueKind.I4])));
    }

    // The argument itself may be an address or unknown: it goes to the callee's own local.
    [Fact]
    public void TheArgumentsTypesDoNotMatter()
    {
        _types.Before = [Integer, null];

        Assert.Equal([Integer], Read(Calling([CliValueKind.I4, CliValueKind.ManagedAddress]))!.Held);
    }

    [Fact]
    public void ACallNothingReachesStaysOne() => Assert.Null(Read(Calling(null)));

    // The filter runs from its offset to its handler's.
    [Theory]
    [InlineData(null, 3, true)]
    [InlineData(0, 3, false)]
    [InlineData(1, 3, false)]
    [InlineData(2, 3, true)]
    [InlineData(0, 1, true)]
    public void ACallInAFilterStaysOne(int? filter, int handler, bool replaced)
    {
        var region = new CilExceptionRegion(
            filter is null ? CilExceptionRegionKind.Catch : CilExceptionRegionKind.Filter, 5, 1, handler, 1, null, filter);

        Assert.Equal(replaced, Read(Calling([CliValueKind.I4], region)) is not null);
    }

    [Fact]
    public void ItNeedsItsInputs()
    {
        var reader = new ProtectedCallSiteReader(_types);
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, 1, Callee));
        Assert.Throws<ArgumentNullException>(() => reader.Read(Calling([CliValueKind.I4]), 1, null!));
    }

    private ProtectedCallSite? Read(InliningCaller caller) => new ProtectedCallSiteReader(_types).Read(caller, 1, Callee);

    private static InliningCaller Calling(CliValueKind[]? stack, params CilExceptionRegion[] regions) => Caller(Producers(
        Body([], [I(0, CilOperation.Nop), I(1, CilOperation.Call), I(2, CilOperation.Return)]) with { ExceptionRegions = [.. regions] },
        [], stack, []));

    private sealed class HeldTypes : IHeldValueTypeReader
    {
        internal ImmutableArray<CliTypeIdentity?>? Before { get; set; }

        internal int Asked { get; private set; }

        public ImmutableArray<CliTypeIdentity?>? Read(InliningCaller caller, int index)
        {
            Asked++;
            return Before;
        }
    }
}
