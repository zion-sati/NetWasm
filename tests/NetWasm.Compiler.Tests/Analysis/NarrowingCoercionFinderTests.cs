// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NarrowingFixtures;

namespace NetWasm.Compiler.Tests.Analysis;

// The finder over fakes of what it asks: the stored values each instruction reports, whether the fit prover knows a
// value fits, and the entry stacks the range analysis is asked for.
public sealed class NarrowingCoercionFinderTests
{
    private static readonly CliTypeIdentity Byte = Type("u1");

    // ldarg.0; stloc.0; ldarg.0; ldc.i4 255; and; stloc.1; ldc.i4.0; ret: the stores are instructions 1 and 5, the and 4.
    private static CilMethodBody Body() => Typed(
        new IntegerCode().Arg(0).Store(0).Arg(0).Ld(255).Op(CilOperation.BitwiseAnd).Store(1).Ld(0).Op(CilOperation.Return)
            .Body([CliValueKind.I4, CliValueKind.I4]),
        locals: [Int32Type, Int32Type]);

    [Fact]
    public void ConstructorRejectsMissingDependency()
    {
        var stores = new Stores(_ => null);
        var prover = new Prover((_, _) => true);
        var ranges = new Ranges();
        Assert.Throws<ArgumentNullException>(() => new NarrowingCoercionFinder(null!, new Types(), prover, ranges));
        Assert.Throws<ArgumentNullException>(() => new NarrowingCoercionFinder(stores, null!, prover, ranges));
        Assert.Throws<ArgumentNullException>(() => new NarrowingCoercionFinder(stores, new Types(), null!, ranges));
        Assert.Throws<ArgumentNullException>(() => new NarrowingCoercionFinder(stores, new Types(), prover, null!));
        Assert.Throws<ArgumentNullException>(() => new NarrowingCoercionFinder(stores, new Types(), prover, ranges).Find(null!));
    }

    [Fact]
    public void AsksTheReaderOnceForEveryInstruction()
    {
        var stores = new Stores(_ => null);
        var finder = new NarrowingCoercionFinder(stores, new Types(), new Prover((_, _) => true), new Ranges());

        Assert.Empty(finder.Find(Validate(Body())));
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7], stores.Asked);
    }

    [Fact]
    public void NothingStoredToANarrowTypeNeedsNeitherTheProverNorTheAnalysis()
    {
        var prover = new Prover((_, _) => true);
        var ranges = new Ranges();
        var finder = new NarrowingCoercionFinder(new Stores(_ => null), new Types(), prover, ranges);

        Assert.Empty(finder.Find(Validate(Body())));
        Assert.Empty(prover.Asked);
        Assert.Equal(0, ranges.Asks);
    }

    // A store to a wide type, or of a value that is not an int32 or a native int, is no site.
    [Fact]
    public void AValueOfAWideDeclaredTypeIsNotASite()
    {
        var prover = new Prover((_, _) => false);
        var finder = new NarrowingCoercionFinder(new Stores(instruction => instruction.Operation == CilOperation.StoreLocal ? Int32Type : null), new Types(), prover, new Ranges());

        Assert.Empty(finder.Find(Validate(Body())));
        Assert.Empty(prover.Asked);
    }

    [Fact]
    public void AReferenceStoredWhereANarrowTypeIsReportedIsNotASite()
    {
        var body = Typed(new IntegerCode().Op(CilOperation.LoadNull).Store(0).Ld(0).Op(CilOperation.Return)
            .Body([CliValueKind.ManagedReference]), locals: [Byte]);
        var prover = new Prover((_, _) => false);
        var finder = new NarrowingCoercionFinder(new Stores(instruction => instruction.Operation == CilOperation.StoreLocal ? Byte : null), new Types(), prover, new Ranges());

        Assert.Empty(finder.Find(Validate(body)));
        Assert.Empty(prover.Asked);
    }

    [Fact]
    public void ANativeIntStoredWhereANarrowTypeIsReportedIsASite()
    {
        var body = Typed(new IntegerCode().Arg(0).Op(CilOperation.ConvertNativeInt).Store(0).Ld(0).Op(CilOperation.Return)
            .Body([CliValueKind.NativeInt]), locals: [Byte]);
        var prover = new Prover((_, _) => false);
        var finder = new NarrowingCoercionFinder(new Stores(instruction => instruction.Operation == CilOperation.StoreLocal ? Byte : null),
            new Types(), prover, new Ranges());

        var found = finder.Find(Validate(body));

        Assert.Equal([new NarrowingCoercion(2, 0, ToByte)], found);
    }

    // Every site its producer proves is done with: no range is asked of the analysis.
    [Fact]
    public void ValuesTheProverKnowsFitWithoutTheAnalysisAreLeftAsTheyAre()
    {
        var prover = new Prover((_, known) => !known);
        var ranges = new Ranges();
        var finder = new NarrowingCoercionFinder(NarrowStores(), new Types(), new Prover((_, _) => true), ranges);
        var onlyFirstPass = new NarrowingCoercionFinder(NarrowStores(), new Types(), prover, ranges);

        Assert.Empty(finder.Find(Validate(Body())));
        Assert.Empty(onlyFirstPass.Find(Validate(Body())));
        Assert.Equal(0, ranges.Asks);
        Assert.Equal([(1, false), (5, false)], prover.Asked.Select(ask => (ask.Consumer, ask.WithKnown)));
    }

    // The analysis is asked for the entry stacks of the consumers not yet proven and of every bitwise operation, which the
    // proof follows back; then each of those is asked again with what the analysis found.
    [Fact]
    public void AValueNotProvenByItsProducerIsAskedAgainWithTheAnalysisAndKeptWhenItStillMayNotFit()
    {
        var prover = new Prover((consumer, known) => consumer == 1 && !known);
        var ranges = new Ranges();
        var finder = new NarrowingCoercionFinder(NarrowStores(), new Types(), prover, ranges);

        var found = finder.Find(Validate(Body()));

        Assert.Equal([new NarrowingCoercion(5, 0, ToByte)], found);
        Assert.Equal(1, ranges.Asks);
        Assert.Equal([4, 5], ranges.Offsets!.Order());
        Assert.Equal([(1, false, false), (5, false, false), (5, true, true)],
            prover.Asked.Select(ask => (ask.Consumer, ask.WithKnown, ReferenceEquals(ask.Known, ranges.Answer))));
    }

    [Fact]
    public void AValueTheAnalysisProvesFitsIsDropped()
    {
        var prover = new Prover((_, known) => known);
        var finder = new NarrowingCoercionFinder(NarrowStores(), new Types(), prover, new Ranges());

        Assert.Empty(finder.Find(Validate(Body())));
    }

    [Fact]
    public void EachSiteTheAnalysisCannotProveCarriesTheConversionOfItsDeclaredType()
    {
        var finder = new NarrowingCoercionFinder(
            new Stores(instruction => instruction.Operation == CilOperation.StoreLocal ? (instruction.Offset == 1 ? Byte : Type("i2")) : null),
            new Types(), new Prover((_, _) => false), new Ranges());

        Assert.Equal(
            [new NarrowingCoercion(1, 0, ToByte), new NarrowingCoercion(5, 0, new(16, false, false, false, false))],
            finder.Find(Validate(Body())));
    }

    private static Stores NarrowStores() =>
        new(instruction => instruction.Operation == CilOperation.StoreLocal ? Byte : null);

    private sealed class Stores(Func<CilInstruction, CliTypeIdentity?> declared) : IStoredValueReader
    {
        public List<int> Asked { get; } = [];

        public void Read(CilMethodBody body, CilInstruction instruction, List<StoredValue> stored)
        {
            Asked.Add(instruction.Offset);
            if (declared(instruction) is { } type) stored.Add(new(1, type));
        }
    }

    private sealed class Prover(Func<int, bool, bool> fits) : IValueFitProver
    {
        public List<(int Consumer, bool WithKnown, IReadOnlyDictionary<int, ImmutableArray<IntegerRange?>>? Known)> Asked { get; } = [];

        public bool Fits(StackSlotProducers producers, CilMethodBody body, int consumer, int slot, NarrowIntegerType target,
            IReadOnlyDictionary<int, ImmutableArray<IntegerRange?>>? known)
        {
            Asked.Add((consumer, known is not null, known));
            return fits(consumer, known is not null);
        }
    }

    private sealed class Ranges : IIntegerRangeAnalysis
    {
        public int Asks { get; private set; }

        public IReadOnlySet<int>? Offsets { get; private set; }

        public IReadOnlyDictionary<int, ImmutableArray<IntegerRange?>> Answer { get; } =
            ImmutableDictionary<int, ImmutableArray<IntegerRange?>>.Empty;

        public IReadOnlyDictionary<int, ImmutableArray<IntegerRange?>> StacksAt(ValidatedControlFlowGraph controlFlow,
            IReadOnlySet<int> offsets)
        {
            Asks++;
            Offsets = offsets;
            return Answer;
        }
    }

    // The narrow types are the primitives; nothing here is an enum.
    private sealed class Types : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            new(new(Fixture, 0x02000004), "Fixture", "Plain", false, [], []);
    }
}
