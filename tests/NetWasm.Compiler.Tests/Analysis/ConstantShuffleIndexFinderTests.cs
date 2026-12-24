// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static ConstantVectorTestSupport;

// The sites whose indices are a constant vector, over fakes of what the finder reads of the body: the locals whose address
// is taken, where control enters, and the producer of each stored value. Instruction 0 of a body is its argument load.
public sealed class ConstantShuffleIndexFinderTests
{
    private static readonly CilOperand.VectorBytes First = new(1, 2);
    private static readonly CilOperand.VectorBytes Second = new(3, 4);

    private readonly Addressed _addressed = new();
    private readonly Entries _entries = new();
    private readonly Producers _producers = new();

    [Fact]
    public void ConstructorAndMethodRejectMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new ConstantShuffleIndexFinder(null!, _entries, _producers));
        Assert.Throws<ArgumentNullException>(() => new ConstantShuffleIndexFinder(_addressed, null!, _producers));
        Assert.Throws<ArgumentNullException>(() => new ConstantShuffleIndexFinder(_addressed, _entries, null!));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!, [new(1, 4)]));
    }

    [Fact]
    public void NoSitesAreNothingAndNothingIsRead()
    {
        Assert.Empty(Finder().Find(Body([Vector(First), Op(CilOperation.Nop)]), []));
        Assert.Empty(Finder().Find(Body([Vector(First), Op(CilOperation.Nop)]), default));

        Assert.Equal((0, 0, 0), (_addressed.Asked, _entries.Asked, _producers.Asked));
    }

    // `ldarg; ldvec; shuffle`: the constant is right before the call.
    [Fact]
    public void AConstantVectorRightBeforeTheCallIsItsIndices()
    {
        var found = Finder().Find(Body([Vector(First), Op(CilOperation.Nop)]), [new(2, 4)]);

        Assert.Equal([new ConstantShuffle(2, 4, First)], found);
        Assert.Empty(_producers.Stores);
    }

    [Fact]
    public void AnythingElseRightBeforeTheCallIsNoConstant() =>
        Assert.Empty(Finder().Find(Body([Op(CilOperation.Nop), Op(CilOperation.Nop)]), [new(2, 4)]));

    [Fact]
    public void AVectorLoadOfNoVectorBytesIsNoConstant() =>
        Assert.Empty(Finder().Find(Body([Op(CilOperation.LoadVector128), Op(CilOperation.Nop)]), [new(2, 4)]));

    // `ldarg; ldvec; stloc 0; nop; ldloc 0; shuffle`: the load of a local whose latest store took the constant.
    [Fact]
    public void ALocalStoredTheConstantIsItsIndices()
    {
        _producers.Answers[2] = 1;

        var found = Finder().Find(Local(), [new(5, 2)]);

        Assert.Equal([new ConstantShuffle(5, 2, First)], found);
        Assert.Equal([2], _producers.Stores);
    }

    [Fact]
    public void ALocalWhoseAddressIsTakenIsNoConstant()
    {
        _addressed.Locals.Add(0);
        _producers.Answers[2] = 1;

        Assert.Empty(Finder().Find(Local(), [new(5, 2)]));
        Assert.Empty(_producers.Stores);
    }

    [Fact]
    public void ALocalNeverStoredIsNoConstant()
    {
        Assert.Empty(Finder().Find(Body([Op(CilOperation.LoadLocal, new CilOperand.Index(0)), Op(CilOperation.Nop)]), [new(2, 4)]));
        Assert.Empty(_producers.Stores);
    }

    [Fact]
    public void AStoreWithNoNamedProducerIsNoConstant() =>
        Assert.Empty(Finder().Find(Local(), [new(5, 2)]));

    [Fact]
    public void AProducerThatIsNoVectorLoadIsNoConstant()
    {
        _producers.Answers[2] = 3;

        Assert.Empty(Finder().Find(Local(), [new(5, 2)]));
    }

    // Control entering between the constant and the shuffle means a path may bring another value: the constant and the call
    // must be in one straight-line run.
    [Theory]
    [InlineData(new int[0], true)]
    [InlineData(new[] { 1 }, true)]
    [InlineData(new[] { 0 }, true)]
    [InlineData(new[] { 6 }, true)]
    [InlineData(new[] { 2 }, false)]
    [InlineData(new[] { 4 }, false)]
    [InlineData(new[] { 5 }, false)]
    public void ControlEnteringBetweenTheConstantAndTheCallStopsTheIndices(int[] entries, bool found)
    {
        _producers.Answers[2] = 1;
        foreach (var entry in entries) _entries.Offsets.Add(entry);

        var result = Finder().Find(Local(), [new(5, 2)]);

        Assert.Equal(found, !result.IsEmpty);
    }

    [Fact]
    public void ADirectConstantIsInTheCallsRunOrNot()
    {
        var body = Body([Vector(First), Op(CilOperation.Nop)]);
        Assert.Single(Finder().Find(body, [new(2, 4)]));

        _entries.Offsets.Add(2);

        Assert.Empty(Finder().Find(body, [new(2, 4)]));
    }

    // Each call reads the latest store of its local before it, and the producers are asked for all the stores at once.
    [Fact]
    public void EachCallTakesTheLatestStoreBeforeItAndTheProducersAreAskedOnce()
    {
        var body = Body([
            Vector(First), Op(CilOperation.StoreLocal, new CilOperand.Index(0)), Op(CilOperation.LoadLocal, new CilOperand.Index(0)), Op(CilOperation.Nop),
            Vector(Second), Op(CilOperation.StoreLocal, new CilOperand.Index(0)), Op(CilOperation.LoadLocal, new CilOperand.Index(0)), Op(CilOperation.Nop),
        ]);
        _producers.Answers[2] = 1;
        _producers.Answers[6] = 5;

        var found = Finder().Find(body, [new(4, 4), new(8, 2)]);

        Assert.Equal([new ConstantShuffle(4, 4, First), new ConstantShuffle(8, 2, Second)], found);
        Assert.Equal([2, 6], _producers.Stores);
        Assert.Equal(1, _producers.Asked);
    }

    // `ldarg; ldvec; stloc 0; nop; ldloc 0; shuffle`
    private static CilMethodBody Local() => Body([
        Vector(First), Op(CilOperation.StoreLocal, new CilOperand.Index(0)), Op(CilOperation.Nop),
        Op(CilOperation.LoadLocal, new CilOperand.Index(0)), Op(CilOperation.Nop)]);

    private static CilInstruction Vector(CilOperand.VectorBytes bytes) => Op(CilOperation.LoadVector128, bytes);

    private ConstantShuffleIndexFinder Finder() => new(_addressed, _entries, _producers);

    private sealed class Addressed : IAddressTakenLocalFinder
    {
        public HashSet<int> Locals { get; } = [];

        public int Asked { get; private set; }

        public IReadOnlySet<int> Find(CilMethodBody body)
        {
            Asked++;
            return Locals;
        }
    }

    private sealed class Entries : INonFallthroughEntryFinder
    {
        public HashSet<int> Offsets { get; } = [];

        public int Asked { get; private set; }

        public IReadOnlySet<int> Find(CilMethodBody body)
        {
            Asked++;
            return Offsets;
        }
    }

    private sealed class Producers : IStoredVectorProducerFinder
    {
        // The producer of each store, where one is named.
        public Dictionary<int, int> Answers { get; } = [];

        public List<int> Stores { get; } = [];

        public int Asked { get; private set; }

        public IReadOnlyDictionary<int, int> Find(CilMethodBody body, IReadOnlyCollection<int> stores)
        {
            Asked++;
            Stores.AddRange(stores);
            return Answers;
        }
    }
}
