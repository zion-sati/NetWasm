// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.LibraryMessages;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.SwitchDecidedBodies;

namespace NetWasm.Compiler.Tests.LibraryMessages;

// A body starts, under the project's switches, at the first instruction that is neither a nop nor a decided test.
public sealed class SwitchDecidedEntryFinderTests
{
    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 5)]
    public void TheEntryIsWhereTheDecidedBranchGoesOn(bool value, int expected) =>
        Assert.Equal(expected, Finder(value).Find(Body(Nop(), Call(), Branch(CilOperation.BranchIfFalse, 5), Nop(), Load(1), Load(2), Return())));

    [Fact]
    public void ABodyWithNoTestStartsAtItsFirstInstruction() => Assert.Equal(0, Finder(true).Find(Body(Load(1), Return())));

    [Fact]
    public void ABodyOfNopsHasNoEntry() => Assert.Null(Finder(true).Find(Body(Nop())));

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new SwitchDecidedEntryFinder(null!));
        Assert.Throws<ArgumentNullException>(() => Finder(true).Find(null!));
    }

    internal static SwitchDecidedEntryFinder Finder(bool value) => new(new DecidedBranchFinder(new Calls(), new Values(value)));
}
