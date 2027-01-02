// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;

namespace NetWasm.Compiler.Wasm.Tests.FieldArguments;

public sealed class StoringInstructionFinderTests
{
    private static readonly HashSet<int> Owned = [5];
    private static readonly HashSet<int> LaneLocals = [6];

    private static int? Find(CliTypeIdentity? stored, params CilOperation[] after)
    {
        CilInstruction[] instructions = [Arg(0, CilOperation.LoadArgument), .. after.Select((operation, index) => At(index + 1, operation))];
        var scan = new FieldArgumentScan(Method([], Block(0, Return(9), instructions)), null, LaneLocals, Owned, HasFilters: false);
        return new StoringInstructionFinder(new Stores(stored)).Find(scan, [.. instructions], 0, Pair);
    }

    [Fact]
    public void AStoreRightAfterTheLoadIntoStorageOfTheTypeIsFound() => Assert.Equal(1, Find(Pair, CilOperation.StoreField));

    [Fact]
    public void NopsBetweenTheLoadAndTheStoreDoNotMatter() => Assert.Equal(3, Find(Pair, CilOperation.Nop, CilOperation.Nop, CilOperation.StoreField));

    [Fact]
    public void AStoreIntoStorageOfAnotherTypeIsNotFound() => Assert.Null(Find(Other, CilOperation.StoreField));

    [Fact]
    public void AnInstructionThatStoresNoFieldsFindsNothing() => Assert.Null(Find(null, CilOperation.Pop));

    [Fact]
    public void ALoadNothingFollowsFindsNothing() => Assert.Null(Find(Pair, CilOperation.Nop));

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new StoringInstructionFinder(new Stores(null));
        Assert.Throws<ArgumentNullException>(() => new StoringInstructionFinder(null!));
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, [], 0, Pair));
        Assert.Throws<ArgumentNullException>(() => finder.Find(new(Method([], Block(0, Return(9))), null, LaneLocals, Owned, false), [], 0, null!));
    }

    private sealed class Stores(CliTypeIdentity? type) : IWholeStoreTypeReader
    {
        public CliTypeIdentity? Read(StructuredMethod method, CilInstruction store, IReadOnlySet<int> ownedStores, IReadOnlySet<int> unframedLocals)
        {
            Assert.Same(Owned, ownedStores);
            Assert.Same(LaneLocals, unframedLocals);
            return type;
        }
    }
}
