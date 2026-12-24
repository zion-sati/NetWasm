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

public sealed class FieldArgumentUseReaderTests
{
    private static readonly ForwardedCall Forwarded = new(5, 1);

    private readonly List<string> _asked = [];

    private FieldArgumentUseReader Create(ForwardedCall? forwarded = null, int? returned = null, int? stored = null, ParameterFieldChain? chain = null) =>
        new(new Forwards(_asked, forwarded), new Returns(_asked, returned), new Stores(_asked, stored), new Chains(_asked, chain));

    private static FieldArgumentScan Scan(bool hasFilters = false) =>
        new(Method([], Block(0, Return(9), Arg(0, CilOperation.LoadArgument))), PairShape, new HashSet<int>(), hasFilters);

    private static FieldArgumentUses? Read(FieldArgumentUseReader reader, CilOperation operation, bool hasFilters = false) =>
        reader.Read(Scan(hasFilters), Block(0, Return(9), Arg(4, operation)), 0, PairArgument);

    [Fact]
    public void AnAddressThatGoesToFieldLoadsIsAFieldRead()
    {
        var chain = new ParameterFieldChain([new ParameterFieldLoad(5, 3, CliValueKind.I4)], 1);

        var uses = Read(Create(chain: chain), CilOperation.LoadArgumentAddress);

        Assert.Equal([new FieldReadUse(4, chain.Loads, 1)], uses!.Reads);
        Assert.Empty(uses.Forwards);
        Assert.Empty(uses.Returns);
        Assert.Empty(uses.Stores);
        Assert.Equal(["chain"], _asked);
    }

    [Fact]
    public void AnAddressThatGoesToNoFieldLoadIsNoUseInPlace() =>
        Assert.Null(Read(Create(), CilOperation.LoadArgumentAddress));

    [Fact]
    public void AnArgumentStoreIsNoUseInPlace()
    {
        Assert.Null(Read(Create(Forwarded, 1, 2), CilOperation.StoreArgument));
        Assert.Empty(_asked);
    }

    [Fact]
    public void AWholeLoadAcallTakesIsForwarded()
    {
        var uses = Read(Create(Forwarded, 1, 2), CilOperation.LoadArgument);

        Assert.Equal([new ForwardedUse(4, Forwarded)], uses!.Forwards);
        Assert.Empty(uses.Returns);
        Assert.Empty(uses.Stores);
        Assert.Empty(uses.Reads);
        Assert.Equal(["forward"], _asked);
    }

    [Fact]
    public void AWholeLoadARetReturnsIsReturned()
    {
        var uses = Read(Create(returned: 8, stored: 2), CilOperation.LoadArgument);

        Assert.Equal([new ReturnedUse(4, 8)], uses!.Returns);
        Assert.Equal(["forward", "return"], _asked);
    }

    [Fact]
    public void AWholeLoadAnStlocStoresIsStored()
    {
        var uses = Read(Create(stored: 6), CilOperation.LoadArgument);

        Assert.Equal([new StoredUse(4, 6)], uses!.Stores);
        Assert.Equal(["forward", "return", "store"], _asked);
    }

    [Fact]
    public void AMethodWithFiltersStoresNothingInPlace()
    {
        Assert.Null(Read(Create(stored: 6), CilOperation.LoadArgument, hasFilters: true));
        Assert.Equal(["forward", "return"], _asked);
    }

    [Fact]
    public void AWholeLoadThatGoesNowhereInPlaceIsNoUse() =>
        Assert.Null(Read(Create(), CilOperation.LoadArgument));

    [Fact]
    public void RejectsMissingCollaboratorsAndArguments()
    {
        var forwards = new Forwards(_asked, null);
        var returns = new Returns(_asked, null);
        var stores = new Stores(_asked, null);
        var chains = new Chains(_asked, null);
        var reader = Create();
        var block = Block(0, Return(9), Arg(4, CilOperation.LoadArgument));

        Assert.Throws<ArgumentNullException>(() => new FieldArgumentUseReader(null!, returns, stores, chains));
        Assert.Throws<ArgumentNullException>(() => new FieldArgumentUseReader(forwards, null!, stores, chains));
        Assert.Throws<ArgumentNullException>(() => new FieldArgumentUseReader(forwards, returns, null!, chains));
        Assert.Throws<ArgumentNullException>(() => new FieldArgumentUseReader(forwards, returns, stores, null!));
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, block, 0, PairArgument));
        Assert.Throws<ArgumentNullException>(() => reader.Read(Scan(), null!, 0, PairArgument));
        Assert.Throws<ArgumentNullException>(() => reader.Read(Scan(), block, 0, null!));
    }

    private sealed class Forwards(List<string> asked, ForwardedCall? found) : IForwardedCallFinder
    {
        public ForwardedCall? Find(ImmutableArray<CilInstruction> instructions, int index)
        {
            asked.Add("forward");
            return found;
        }
    }

    private sealed class Returns(List<string> asked, int? found) : IReturnedArgumentFinder
    {
        public int? Find(StructuredBlockDefinition block, int index, StructResultShape? returnShape, FieldArgument fieldArgument)
        {
            asked.Add("return");
            return found;
        }
    }

    private sealed class Stores(List<string> asked, int? found) : IStoringLocalFinder
    {
        public int? Find(StructuredMethod method, ImmutableArray<CilInstruction> instructions, int index, CliTypeIdentity type,
            IReadOnlySet<int> laneLocals)
        {
            asked.Add("store");
            return found;
        }
    }

    private sealed class Chains(List<string> asked, ParameterFieldChain? found) : IParameterFieldChainReader
    {
        public ParameterFieldChain? Read(ImmutableArray<CilInstruction> instructions, int index, FieldArgument fieldArgument)
        {
            asked.Add("chain");
            return found;
        }
    }
}
