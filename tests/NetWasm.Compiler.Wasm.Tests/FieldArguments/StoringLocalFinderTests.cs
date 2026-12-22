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

public sealed class StoringLocalFinderTests
{
    private static StructuredMethod MethodWithLocals(params CliTypeIdentity[] locals) =>
        Method([.. locals], Block(0, Return(9), Arg(0, CilOperation.LoadArgument)));

    private static int? Find(StructuredMethod method, CilInstruction[] instructions, params int[] laneLocals) =>
        new StoringLocalFinder().Find(method, [.. instructions], 0, Pair, new HashSet<int>(laneLocals));

    private static CilInstruction[] LoadThenStore(int local, params CilOperation[] between) =>
    [
        Arg(0, CilOperation.LoadArgument),
        .. between.Select((operation, index) => At(index + 1, operation)),
        Arg(between.Length + 1, CilOperation.StoreLocal, local),
    ];

    [Fact]
    public void AStoreRightAfterTheLoadIntoALocalOfTheTypeIsFound() =>
        Assert.Equal(1, Find(MethodWithLocals(Pair), LoadThenStore(0)));

    [Fact]
    public void NopsBetweenTheLoadAndTheStoreDoNotMatter() =>
        Assert.Equal(3, Find(MethodWithLocals(Pair), LoadThenStore(0, CilOperation.Nop, CilOperation.Nop)));

    [Fact]
    public void AStoreIntoALocalInLanesIsNotFound() =>
        Assert.Null(Find(MethodWithLocals(Pair), LoadThenStore(0), 0));

    [Fact]
    public void AStoreIntoALocalOfAnotherTypeIsNotFound() =>
        Assert.Null(Find(MethodWithLocals(Other), LoadThenStore(0)));

    [Fact]
    public void AStoreIntoALocalTheMethodDoesNotDeclareIsNotFound() =>
        Assert.Null(Find(MethodWithLocals(Pair), LoadThenStore(1)));

    [Fact]
    public void AnInstructionThatIsNoStoreFindsNothing() =>
        Assert.Null(Find(MethodWithLocals(Pair), [Arg(0, CilOperation.LoadArgument), At(1, CilOperation.Pop)]));

    [Fact]
    public void ALoadNothingFollowsFindsNothing() =>
        Assert.Null(Find(MethodWithLocals(Pair), [Arg(0, CilOperation.LoadArgument), At(1, CilOperation.Nop)]));
}
