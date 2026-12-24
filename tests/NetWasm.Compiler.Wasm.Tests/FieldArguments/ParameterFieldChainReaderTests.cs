// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;

namespace NetWasm.Compiler.Wasm.Tests.FieldArguments;

public sealed class ParameterFieldChainReaderTests
{
    private static ParameterFieldChain? Read(params CilInstruction[] instructions) =>
        new ParameterFieldChainReader(new FieldPlaces()).Read([.. instructions], 0, PairArgument);

    [Fact]
    public void AnAddressThatGoesToOneFieldLoadReadsTheParameterOfThatFieldsLane()
    {
        var chain = Read(Arg(0, CilOperation.LoadArgumentAddress), LoadField(1, "B"));

        Assert.Equal([new ParameterFieldLoad(1, 4, CliValueKind.I4)], chain!.Loads);
        Assert.Equal(1, chain.Last);
    }

    [Fact]
    public void NopsBetweenTheAddressAndTheLoadDoNotMatter()
    {
        var chain = Read(Arg(0, CilOperation.LoadArgumentAddress), At(1, CilOperation.Nop), LoadField(2, "A"));

        Assert.Equal([new ParameterFieldLoad(2, 3, CliValueKind.I4)], chain!.Loads);
        Assert.Equal(2, chain.Last);
    }

    // ldarga; dup; ldfld A; stloc; dup; ldfld B; stloc; ldfld B: the entry copy of a split argument.
    [Fact]
    public void AChainOfDuplicatedLoadsStoredIntoLocalsEndingInALoadReadsEachOfThem()
    {
        var chain = Read(
            Arg(0, CilOperation.LoadArgumentAddress), At(1, CilOperation.Duplicate), LoadField(2, "A"), Arg(3, CilOperation.StoreLocal),
            At(4, CilOperation.Duplicate), LoadField(5, "B"), Arg(6, CilOperation.StoreLocal), LoadField(7, "A"));

        Assert.Equal(
            [new ParameterFieldLoad(2, 3, CliValueKind.I4), new ParameterFieldLoad(5, 4, CliValueKind.I4), new ParameterFieldLoad(7, 3, CliValueKind.I4)],
            chain!.Loads);
        Assert.Equal(7, chain.Last);
    }

    [Fact]
    public void ALoadTheLaneResolverCannotPlaceIsNoChain() =>
        Assert.Null(Read(Arg(0, CilOperation.LoadArgumentAddress), LoadField(1, "missing")));

    [Fact]
    public void ALoadOfAFieldThatNamesNoLaneIsNoChain() =>
        Assert.Null(Read(Arg(0, CilOperation.LoadArgumentAddress), LoadField(1, "C")));

    [Fact]
    public void AnUnplacedLoadInTheMiddleOfAChainIsNoChain() =>
        Assert.Null(Read(
            Arg(0, CilOperation.LoadArgumentAddress), At(1, CilOperation.Duplicate), LoadField(2, "missing"), Arg(3, CilOperation.StoreLocal),
            LoadField(4, "A")));

    [Fact]
    public void AnAddressThatGoesElsewhereIsNoChain() =>
        Assert.Null(Read(Arg(0, CilOperation.LoadArgumentAddress), At(1, CilOperation.Pop)));

    [Fact]
    public void AnAddressNothingFollowsIsNoChain() =>
        Assert.Null(Read(Arg(0, CilOperation.LoadArgumentAddress)));

    [Fact]
    public void RejectsAMissingReader() =>
        Assert.Throws<ArgumentNullException>(() => new ParameterFieldChainReader(null!));
}
