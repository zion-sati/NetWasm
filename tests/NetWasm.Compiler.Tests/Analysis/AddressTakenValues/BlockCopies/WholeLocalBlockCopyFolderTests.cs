// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies.BlockCopyFixtures;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies;

// The folder's own decisions, over fakes of what it asks: a copy is folded when its operands are read, name two locals of
// one value type, and cover it; a copy that is volatile, or whose carriers an earlier fold took, stays; the folded body
// goes to the propagator with the destinations that were folded.
public sealed class WholeLocalBlockCopyFolderTests
{
    private static readonly CliTypeIdentity Reference = CliTypeIdentity.Named(Assembly, "Fixture", "Reference", isValueType: false);
    private static readonly CopyLength WholeBig = new(null, Big);

    private readonly FakePropagator _propagator = new();

    [Fact]
    public void FoldsACopyIntoALoadAndAStoreAndHandsTheBodyToThePropagator()
    {
        var body = Copy("sizeof through converted addresses");
        var operands = new FakeOperands([new CopyOperands(1, 0, WholeBig, [0, 1, 2, 3, 4])]);

        var result = Folder(operands).Rewrite(body);

        Assert.Same(_propagator.Result, result);
        Assert.Equal([CilOperation.LoadLocal, CilOperation.StoreLocal, CilOperation.Return],
            _propagator.Body!.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal([0, 1], _propagator.Body.Instructions.Take(2).Select(static instruction => ((CilOperand.Index)instruction.Operand).Value));
        Assert.Equal([1], _propagator.Folded);
        Assert.Equal([(5, 3)], operands.Reads);
    }

    [Fact]
    public void ReadsTheOperandsFromThePrefixAndRemovesAnUnalignedPrefix()
    {
        var body = Body([Big, Big, Int32Local], code => Addresses(code)
            .Op(CilOperation.SizeOf, new CilOperand.TypeIdentity(Big)).Op(CilOperation.Unaligned, new CilOperand.Index(1))
            .Op(CilOperation.CopyBlock).Return());
        var operands = new FakeOperands([new CopyOperands(1, 0, WholeBig, [0, 1, 2])]);

        Folder(operands).Rewrite(body);

        Assert.Equal([CilOperation.LoadLocal, CilOperation.StoreLocal, CilOperation.Return],
            _propagator.Body!.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal([(3, 3)], operands.Reads);
    }

    [Fact]
    public void ACopyWhoseCarriersAnEarlierFoldTookStays()
    {
        var body = Body([Big, Big, Int32Local], code => Addresses(code)
            .Op(CilOperation.SizeOf, new CilOperand.TypeIdentity(Big)).Op(CilOperation.CopyBlock)
            .Op(CilOperation.LoadLocal, new CilOperand.Index(0)).Op(CilOperation.Pop)
            .Local(CilOperation.LoadLocalAddress, 1).Local(CilOperation.LoadLocalAddress, 0)
            .Op(CilOperation.SizeOf, new CilOperand.TypeIdentity(Big)).Op(CilOperation.CopyBlock).Return());
        var operands = new FakeOperands([new CopyOperands(1, 0, WholeBig, [0, 1, 2]), new CopyOperands(1, 0, WholeBig, [2, 6, 7, 8])]);

        Folder(operands).Rewrite(body);

        Assert.Equal(1, _propagator.Body!.Instructions.Count(static instruction => instruction.Operation == CilOperation.CopyBlock));
        Assert.Equal(2, operands.Reads.Count);
    }

    [Fact]
    public void AVolatileCopyStays()
    {
        var body = Copy("volatile copy");

        Assert.Same(body, Folder(new FakeOperands([new CopyOperands(1, 0, WholeBig, [0, 1, 2])])).Rewrite(body));
        Assert.Equal(0, _propagator.Calls);
    }

    [Theory]
    [InlineData("operands that cannot be read")]
    [InlineData("a copy onto itself")]
    [InlineData("a destination without a declared type")]
    [InlineData("a destination that is no value type")]
    [InlineData("locals of two types")]
    [InlineData("a length that does not cover the type")]
    public void ACopyThatDoesNotQualifyStays(string reason)
    {
        var locals = reason switch
        {
            "a destination that is no value type" => new[] { Reference, Reference, Int32Local },
            "locals of two types" => [Big, Int64Local, Int32Local],
            _ => [Big, Big, Int32Local],
        };
        var body = Body(locals, code => Addresses(code)
            .Op(CilOperation.SizeOf, new CilOperand.TypeIdentity(Big)).Op(CilOperation.CopyBlock).Return());
        CopyOperands? operands = reason switch
        {
            "operands that cannot be read" => null,
            "a copy onto itself" => new(0, 0, WholeBig, [0, 1, 2]),
            "a destination without a declared type" => new(7, 0, WholeBig, [0, 1, 2]),
            _ => new(1, 0, WholeBig, [0, 1, 2]),
        };

        var result = Folder(new FakeOperands([operands]), new FakeCoverage(reason != "a length that does not cover the type")).Rewrite(body);

        Assert.Same(body, result);
        Assert.Equal(0, _propagator.Calls);
    }

    [Fact]
    public void ABodyWithoutABlockCopyIsReturnedAsIs()
    {
        var body = Body([Big], code => code.Return());
        var operands = new FakeOperands([null]);

        Assert.Same(body, Folder(operands).Rewrite(body));
        Assert.Empty(operands.Reads);
    }

    [Fact]
    public void ADisabledFolderReturnsTheBodyAsIs()
    {
        var body = Copy("sizeof through converted addresses");
        var operands = new FakeOperands([new CopyOperands(1, 0, WholeBig, [0, 1, 2, 3, 4])]);

        Assert.Same(body, Folder(operands, enabled: false).Rewrite(body));
        Assert.Empty(operands.Reads);
    }

    [Fact]
    public void RequiresABody() =>
        Assert.Throws<ArgumentNullException>(() => Folder(new FakeOperands([null])).Rewrite(null!));

    [Fact]
    public void RequiresItsCollaborators()
    {
        var program = new Program();
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var stacks = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
        var counter = new SlotAccessCounter();
        var operands = new FakeOperands([null]);
        var coverage = new FakeCoverage(true);

        Assert.Throws<ArgumentNullException>(() => new WholeLocalBlockCopyFolder(null!, stacks, counter, operands, coverage, _propagator, true));
        Assert.Throws<ArgumentNullException>(() => new WholeLocalBlockCopyFolder(graphs, null!, counter, operands, coverage, _propagator, true));
        Assert.Throws<ArgumentNullException>(() => new WholeLocalBlockCopyFolder(graphs, stacks, null!, operands, coverage, _propagator, true));
        Assert.Throws<ArgumentNullException>(() => new WholeLocalBlockCopyFolder(graphs, stacks, counter, null!, coverage, _propagator, true));
        Assert.Throws<ArgumentNullException>(() => new WholeLocalBlockCopyFolder(graphs, stacks, counter, operands, null!, _propagator, true));
        Assert.Throws<ArgumentNullException>(() => new WholeLocalBlockCopyFolder(graphs, stacks, counter, operands, coverage, null!, true));
    }

    [Fact]
    public void TheFactoryComposesAFolderThatFoldsAWholeLocalCopy()
    {
        var program = new Program();
        var body = Copy("sizeof through converted addresses");

        var folded = WholeLocalBlockCopyFolderFactory.Create(new ControlFlowGraphBuilderFactory().Create(),
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program),
            new OperandCalledMethodResolver(), program, program, enabled: true).Rewrite(body);

        Assert.DoesNotContain(folded.Instructions, static instruction => instruction.Operation == CilOperation.CopyBlock);
    }

    [Fact]
    public void TheFactoryHonorsTheDisabledSwitch()
    {
        var program = new Program();
        var body = Copy("sizeof through converted addresses");

        var folded = WholeLocalBlockCopyFolderFactory.Create(new ControlFlowGraphBuilderFactory().Create(),
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program),
            new OperandCalledMethodResolver(), program, program, enabled: false).Rewrite(body);

        Assert.Same(body, folded);
    }

    private WholeLocalBlockCopyFolder Folder(ICopyOperandReader operands, ICopyCoverageChecker? coverage = null, bool enabled = true)
    {
        var program = new Program();
        return new(new ControlFlowGraphBuilderFactory().Create(),
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program),
            new SlotAccessCounter(), operands, coverage ?? new FakeCoverage(true), _propagator, enabled);
    }

    // Reads the operands it is given, one per read, and records the consumer and stack length it was asked for.
    private sealed class FakeOperands(params CopyOperands?[] reads) : ICopyOperandReader
    {
        public List<(int Consumer, int StackLength)> Reads { get; } = [];

        public CopyOperands? Read(CopyScan scan, int consumer, int stackLength)
        {
            Reads.Add((consumer, stackLength));
            return reads[Math.Min(Reads.Count, reads.Length) - 1];
        }
    }

    private sealed class FakeCoverage(bool covers) : ICopyCoverageChecker
    {
        public bool Check(CopyLength length, CliTypeIdentity type) => covers;
    }

    // Records the body and the folded destinations it was given and answers a body of its own.
    private sealed class FakePropagator : ICopyPropagator
    {
        public CilMethodBody? Body { get; private set; }

        public HashSet<int>? Folded { get; private set; }

        public int Calls { get; private set; }

        public CilMethodBody Result { get; } = Body([Big], code => code.Return());

        public CilMethodBody Propagate(CilMethodBody body, HashSet<int> folded)
        {
            Calls++;
            Body = body;
            Folded = folded;
            return Result;
        }
    }
}
