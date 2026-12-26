// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class ObjectArgumentUseReaderTests
{
    private static readonly MethodInstanceModel Next = Method(1, "Next", isStatic: false, Pair, Pair);
    private readonly Parts _parts = new();

    private ObjectArgumentUseReader Reader() => new(_parts, new NonFallthroughEntryFinder(), _parts,
        new StackValueConsumerFinder(new StackEffectResolver(new OperandMethodResolver())), _parts);

    private ImmutableArray<ObjectArgumentUse> Read(CilBuilder code, int argument = 0)
    {
        _parts.Body = Body(code);
        return Reader().Read(Next, argument, Pair);
    }

    private static CilBuilder ReadField(CilBuilder code, int argument) => code.Local(CilOperation.LoadArgument, argument)
        .Access(CilOperation.LoadField, First).Op(CilOperation.Pop);

    [Fact]
    public void EveryLoadOfTheArgumentIsClassifiedByWhatTakesIt()
    {
        var uses = Read(ReadField(ReadField(ReadField(new(), 0), 1), 0).Return());

        Assert.Equal([new(ObjectArgumentUseKind.Field, 0), new(ObjectArgumentUseKind.Field, 6)], uses.ToArray());
        Assert.Equal([(0, 1), (6, 7)], _parts.Asked);
        Assert.Equal(Pair, _parts.AskedType);
    }

    [Fact]
    public void AnArgumentNeverLoadedHasNoUses()
    {
        var uses = Read(ReadField(new(), 1).Return());

        Assert.False(uses.IsDefault);
        Assert.Empty(uses);
    }

    // The consumer finder does not follow a return.
    [Fact]
    public void AReturnRightAfterTheLoadTakesTheObject()
    {
        Read(new CilBuilder().Local(CilOperation.LoadArgument, 0).Return());

        Assert.Equal([(0, 1)], _parts.Asked);
    }

    // The return may take another path's value.
    [Fact]
    public void AReturnThatPathsJoinAtIsUnknown() =>
        Assert.True(Read(new CilBuilder().Local(CilOperation.LoadArgument, 1).Branch(CilOperation.BranchIfTrue, "own")
            .Local(CilOperation.LoadArgument, 1).Branch(CilOperation.Branch, "end")
            .Label("own").Local(CilOperation.LoadArgument, 0).Label("end").Return()).IsDefault);

    [Fact]
    public void OneUseTheClassifierDoesNotKnowIsUnknown()
    {
        _parts.Refused = 4;

        Assert.True(Read(ReadField(ReadField(new(), 0), 0).Return()).IsDefault);
    }

    [Theory]
    [InlineData(CilOperation.StoreArgument)]
    [InlineData(CilOperation.LoadArgumentAddress)]
    public void AnArgumentWrittenOrAddressedIsUnknown(CilOperation operation)
    {
        CilBuilder Code(int argument) => operation == CilOperation.StoreArgument
            ? ReadField(new CilBuilder().Op(CilOperation.LoadNull).Local(operation, argument), 0).Return()
            : ReadField(new CilBuilder().Local(operation, argument).Op(CilOperation.Pop), 0).Return();

        Assert.True(Read(Code(0)).IsDefault);
        Assert.False(Read(Code(1)).IsDefault);
    }

    // Code no path reaches has no stack to read.
    [Fact]
    public void ALoadNothingReachesIsNoUse()
    {
        _parts.Unreached = 0;

        Assert.Equal([new(ObjectArgumentUseKind.Field, 3)], Read(ReadField(ReadField(new(), 0), 0).Return()).ToArray());
    }

    [Fact]
    public void AMethodWithoutABodyIsUnknown()
    {
        _parts.Body = null;
        Assert.True(Reader().Read(Next, 0, Pair).IsDefault);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var entries = new NonFallthroughEntryFinder();
        var consumers = new StackValueConsumerFinder(new StackEffectResolver(new OperandMethodResolver()));

        Assert.Throws<ArgumentNullException>(() => new ObjectArgumentUseReader(null!, entries, _parts, consumers, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectArgumentUseReader(_parts, null!, _parts, consumers, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectArgumentUseReader(_parts, entries, null!, consumers, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectArgumentUseReader(_parts, entries, _parts, null!, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectArgumentUseReader(_parts, entries, _parts, consumers, null!));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!, 0, Pair));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(Next, 0, null!));
    }

    // One body, whose uses are all of fields but one.
    private sealed class Parts : IExactArgumentBodyReader, IObjectReplacementMethodReader, IObjectConsumerClassifier
    {
        public CilMethodBody? Body { get; set; }

        public CilMethodBody? Read(MethodInstanceModel method, int argument, CliTypeIdentity exactType) => Body;

        public int? Unreached { get; set; }

        public int? Refused { get; set; }

        public List<(int Load, int Consumer)> Asked { get; } = [];

        public CliTypeIdentity? AskedType { get; private set; }

        public ObjectReplacementMethod Read(CilMethodBody body, IReadOnlySet<int> entries)
        {
            var facts = Facts(body);
            return facts with
            {
                EntryStacks = facts.EntryStacks.Where(pair => pair.Key != Unreached).ToDictionary(),
            };
        }

        public ObjectArgumentUse? Classify(ObjectReplacementMethod method, int load, int consumer, CliTypeIdentity exactType)
        {
            Asked.Add((load, consumer));
            AskedType = exactType;
            return consumer == Refused ? null : new(ObjectArgumentUseKind.Field, load);
        }
    }
}
