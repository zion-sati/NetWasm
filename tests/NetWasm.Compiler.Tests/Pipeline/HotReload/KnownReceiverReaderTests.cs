// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class KnownReceiverReaderTests
{
    private const int Call = 2;

    [Theory]
    [InlineData(CilOperation.Constrained, true, true)]
    [InlineData(CilOperation.Box, true, true)]
    [InlineData(CilOperation.CastClass, true, false)]
    [InlineData(CilOperation.Constrained, false, false)]
    [InlineData(CilOperation.Box, false, false)]
    public void TheValueTypeRightBeforeTheCallIsTheReceivers(CilOperation before, bool isValueType, bool isKnown) => Assert.Equal(isKnown, IsKnown(before, isValueType: isValueType));

    // A box before a call with parameters is the last of them, and before a static one it is its argument.
    [Theory]
    [InlineData(1, false)]
    [InlineData(1, true)]
    public void ABoxIsTheReceiverOfAMethodWithoutParametersOnly(int parameters, bool isStatic)
    {
        Assert.False(IsKnown(CilOperation.Box, Method(parameters, isStatic)));
        Assert.True(IsKnown(CilOperation.Constrained, Method(parameters, isStatic)));
        Assert.False(IsKnown(CilOperation.Box, new CilOperand.Entity(new(new("App"), 1))));
    }

    [Fact]
    public void ABranchToTheCallMayBringAnotherBox()
    {
        Assert.False(IsKnown(CilOperation.Box, first: new CilOperand.BranchTarget(Call)));
        Assert.False(IsKnown(CilOperation.Box, first: new CilOperand.SwitchTargets([0, Call])));
        Assert.True(IsKnown(CilOperation.Box, first: new CilOperand.BranchTarget(Call - 1)));
        Assert.True(IsKnown(CilOperation.Box, first: new CilOperand.SwitchTargets([0, 1])));
    }

    [Fact]
    public void NeedsItsParts() => Assert.Throws<ArgumentNullException>("branches", static () => new KnownReceiverReader(null!));

    [Fact]
    public void ACallThatComesFirstHasNothingBeforeIt() => Assert.Null(new KnownReceiverReader(new BranchEntryChecker()).Read([new(0, 1, CilOperation.Call, Method(0, false))], 0));

    private static bool IsKnown(CilOperation before, CilOperand? called = null, CilOperand? first = null, bool isValueType = true)
    {
        var read = new KnownReceiverReader(new BranchEntryChecker()).Read(
            [new(0, 1, CilOperation.Branch, first ?? new CilOperand.None()), new(1, 2, before, new CilOperand.TypeIdentity(Kind(isValueType))),
                new(2, 3, CilOperation.Call, called ?? Method(0, false))], Call);
        Assert.True(read is null || read == Kind(isValueType: true));
        return read is not null;
    }

    private static CliTypeIdentity Kind(bool isValueType) => CliTypeIdentity.Named(new("App"), "", "Kind", isValueType);

    private static CilOperand.MethodInstance Method(int parameters, bool isStatic)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void, [.. Enumerable.Repeat(CliValueKind.I4, parameters)]);
        return new CilOperand.MethodInstance(new(new(new(new("App"), 0x06000001), new(new("App"), 0x02000001), "ToString", isStatic, signature, 1), CliTypeIdentity.Named(new("App"), "", "Kind", true), [], signature));
    }
}
