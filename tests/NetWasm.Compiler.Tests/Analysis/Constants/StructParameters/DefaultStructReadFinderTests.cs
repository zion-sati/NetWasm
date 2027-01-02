// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.StructParameters;
using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

namespace NetWasm.Compiler.Tests.Analysis.Constants.StructParameters;

using static ConstantRewriteTestSupport;
using static PropagationFixtures;

public sealed class DefaultStructReadFinderTests
{
    private static readonly AssemblyIdentity Program = new("Program");
    private static readonly ScalarConstant?[] Default = [new ScalarConstant.DefaultStruct()];

    [Theory]
    [InlineData(CliValueKind.I4, CilOperation.LoadInt32)]
    [InlineData(CliValueKind.I8, CilOperation.LoadInt64)]
    [InlineData(CliValueKind.ManagedReference, CilOperation.LoadNull)]
    public void AFieldLoadBecomesTheZeroTheFieldHolds(CliValueKind kind, CilOperation expected)
    {
        foreach (var operand in new CilOperand[] { Definition(kind), Instance(kind) })
        {
            var replaced = Finder(kind).Find(Body(operand), 0, Default);

            Assert.Equal([0, 2], replaced.Keys.Order());
            Assert.Equal((CilOperation.Nop, 0), (replaced[0].Operation, replaced[0].Offset));
            Assert.Equal((expected, 2), (replaced[2].Operation, replaced[2].Offset));
        }
    }

    // The copy scalar replacement makes for an inlined callee: ldarga.0; dup; ldfld; stloc.0; ldfld. One struct field among
    // the loads keeps them all.
    [Theory]
    [InlineData(CliValueKind.I4, true)]
    [InlineData(CliValueKind.ValueType, false)]
    public void EachLoadOfACopysFieldsDoes(CliValueKind first, bool replaces)
    {
        var body = Bodied(Static(1, CliValueKind.ValueType), At(0, CilOperation.LoadArgumentAddress, 0), Instruction(1, CilOperation.Duplicate),
            Instruction(2, CilOperation.LoadField, Instance(first)), At(3, CilOperation.StoreLocal, 0),
            Instruction(4, CilOperation.LoadField, Instance(CliValueKind.ManagedReference)), Instruction(5, CilOperation.Return));

        var replaced = Finder(CliValueKind.I4).Find(body, 0, Default);

        Assert.Equal(replaces ? [CilOperation.Nop, CilOperation.Nop, CilOperation.LoadInt32, CilOperation.LoadNull] : [],
            replaced.OrderBy(static pair => pair.Key).Select(static pair => pair.Value.Operation));
        Assert.Equal(replaces ? [0, 1, 2, 4] : [], replaced.Keys.Order());
    }

    [Fact]
    public void AFieldNoOneConstantIsKeepsItsLoad() =>
        Assert.Empty(Finder(CliValueKind.ValueType).Find(Body(Definition(CliValueKind.ValueType)), 0, Default));

    [Fact]
    public void AParameterOfAnyOtherValueIsNotRead()
    {
        Assert.Empty(Finder(CliValueKind.I4).Find(Body(Definition(CliValueKind.I4)), 0, [null]));
        Assert.Empty(Finder(CliValueKind.I4).Find(Body(Definition(CliValueKind.I4)), 0, [new ScalarConstant.SpanLength(0)]));
    }

    [Fact]
    public void ALoadABranchEntersTakesAnotherAddress()
    {
        var body = Bodied(Static(1, CliValueKind.ValueType), At(0, CilOperation.LoadArgumentAddress, 0), Instruction(1, CilOperation.Nop),
            Instruction(2, CilOperation.LoadField, Definition(CliValueKind.I4)), Branch(3, CilOperation.BranchIfTrue, 2),
            Instruction(4, CilOperation.Return));

        Assert.Empty(Finder(CliValueKind.I4).Find(body, 0, Default));
    }

    // A span's Length property is a read too, which the span rule answers.
    [Fact]
    public void AReadThatIsNoFieldLoadIsLeft() =>
        Assert.Empty(Finder(CliValueKind.I4).Find(Bodied(Static(1, CliValueKind.ValueType), At(0, CilOperation.LoadArgumentAddress, 0),
            Instruction(1, CilOperation.Nop), Instruction(2, CilOperation.Call), Instruction(3, CilOperation.Return)), 0, Default));

    [Fact]
    public void CountsTheReceiverBeforeTheParameters()
    {
        var reads = new Reads();

        new DefaultStructReadFinder(reads, new ParameterFieldLoadReader(), new Fields(CliValueKind.I4), new FreshFieldDefaultReader(), new BranchTargetFinder())
            .Find(Body(Definition(CliValueKind.I4)), 1, Default);

        Assert.Equal(1, reads.Argument);
    }

    [Fact]
    public void NeedsItsPartsAndItsArguments()
    {
        var (reads, loads, fields, defaults, targets) = (new Reads(), new ParameterFieldLoadReader(), new Fields(CliValueKind.I4), new FreshFieldDefaultReader(), new BranchTargetFinder());
        Assert.Throws<ArgumentNullException>(() => new DefaultStructReadFinder(null!, loads, fields, defaults, targets));
        Assert.Throws<ArgumentNullException>(() => new DefaultStructReadFinder(reads, null!, fields, defaults, targets));
        Assert.Throws<ArgumentNullException>(() => new DefaultStructReadFinder(reads, loads, null!, defaults, targets));
        Assert.Throws<ArgumentNullException>(() => new DefaultStructReadFinder(reads, loads, fields, null!, targets));
        Assert.Throws<ArgumentNullException>(() => new DefaultStructReadFinder(reads, loads, fields, defaults, null!));
        Assert.Throws<ArgumentNullException>(() => Finder(CliValueKind.I4).Find(null!, 0, Default));
        Assert.Throws<ArgumentNullException>(() => Finder(CliValueKind.I4).Find(Body(Definition(CliValueKind.I4)), 0, null!));
    }

    private static DefaultStructReadFinder Finder(CliValueKind kind) =>
        new(new Reads(), new ParameterFieldLoadReader(), new Fields(kind), new FreshFieldDefaultReader(), new BranchTargetFinder());

    // ldarga.0; nop; ldfld; ret
    private static ManagedMethodBody Body(CilOperand field) => Bodied(Static(1, CliValueKind.ValueType),
        At(0, CilOperation.LoadArgumentAddress, 0), Instruction(1, CilOperation.Nop), Instruction(2, CilOperation.LoadField, field),
        Instruction(3, CilOperation.Return));

    private static FieldDefinitionModel Field(CliValueKind kind) => new(new(Program, 0x04000001), new(Program, 0x02000001), "_symbol", kind, false);

    private static CilOperand.Entity Definition(CliValueKind kind) => new(Field(kind).Key);

    private static CilOperand.FieldInstance Instance(CliValueKind kind) => new(new FieldInstanceModel(Field(kind),
        CliTypeIdentity.Named(Program, "Program", "Format", isValueType: true), Field(kind).SignatureType));

    private sealed class Reads : IUnchangedParameterReadFinder
    {
        public int Argument { get; private set; } = -1;

        public ImmutableArray<int> Find(ManagedMethodBody method, int argument)
        {
            Argument = argument;
            return [0];
        }
    }

    private sealed class Fields(CliValueKind kind) : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => Field(kind);
    }
}
