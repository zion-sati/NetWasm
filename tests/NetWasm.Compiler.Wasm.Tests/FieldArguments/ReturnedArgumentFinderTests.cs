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

public sealed class ReturnedArgumentFinderTests
{
    private static int? Find(StructuredBlockDefinition block, StructResultShape? returnShape = null, bool hasShape = true) =>
        new ReturnedArgumentFinder().Find(block, 0, hasShape ? returnShape ?? PairShape : null, PairArgument);

    [Fact]
    public void ARetRightAfterTheLoadReturnsTheArgument() =>
        Assert.Equal(7, Find(Block(0, Return(7), Arg(0, CilOperation.LoadArgument))));

    [Fact]
    public void NopsBetweenTheLoadAndTheRetDoNotMatter() =>
        Assert.Equal(7, Find(Block(0, Return(7), Arg(0, CilOperation.LoadArgument), At(1, CilOperation.Nop), At(2, CilOperation.Nop))));

    [Fact]
    public void AMethodThatReturnsNoShapeReturnsNoArgument() =>
        Assert.Null(Find(Block(0, Return(7), Arg(0, CilOperation.LoadArgument)), hasShape: false));

    [Fact]
    public void AMethodThatReturnsAnotherTypeReturnsNoArgument()
    {
        var other = new StructResultShape(Other, [new(0, 4, IntType, CliValueKind.I4)], 4);

        Assert.Null(Find(Block(0, Return(7), Arg(0, CilOperation.LoadArgument)), other));
    }

    [Fact]
    public void AnInstructionBetweenTheLoadAndTheRetMeansTheLoadIsNotReturnedWhole() =>
        Assert.Null(Find(Block(0, Return(7), Arg(0, CilOperation.LoadArgument), At(1, CilOperation.Pop))));

    [Fact]
    public void ABlockThatDoesNotEndInARetReturnsNothing() =>
        Assert.Null(Find(Block(0, new StructuredFallthroughExit(null), Arg(0, CilOperation.LoadArgument))));

    [Fact]
    public void ABlockThatEndsInAnotherTerminalReturnsNothing() =>
        Assert.Null(Find(Block(0, new StructuredTerminalExit(At(7, CilOperation.Throw)), Arg(0, CilOperation.LoadArgument))));
}
