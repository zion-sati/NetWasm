// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.Structured.StructuredContractFixtures;
using New = NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

// The contract validator over fakes of its four actors: the order it asks them in and what each is given.
public sealed class StructuredInstructionContractValidatorTests
{
    [Fact]
    public void ConstructorRejectsMissingDependency()
    {
        var fakes = new Fakes();
        Assert.Throws<ArgumentNullException>(() => new New.StructuredInstructionContractValidator(null!, fakes, fakes, fakes));
        Assert.Throws<ArgumentNullException>(() => new New.StructuredInstructionContractValidator(fakes, null!, fakes, fakes));
        Assert.Throws<ArgumentNullException>(() => new New.StructuredInstructionContractValidator(fakes, fakes, null!, fakes));
        Assert.Throws<ArgumentNullException>(() => new New.StructuredInstructionContractValidator(fakes, fakes, fakes, null!));
        Assert.Throws<ArgumentNullException>(() => new New.StructuredInstructionContractValidator(fakes, fakes, fakes, fakes).Validate(null!));
    }

    [Fact]
    public void IndexesTheSourceOnceThenMatchesEachBlocksInstructionsItsExitAndItsRange()
    {
        var fakes = new Fakes();
        var method = Method();
        var block = method.Blocks[method.EntryBlock] with { Instructions = [I(0, CilOperation.Nop), I(1, CilOperation.Nop)] };
        method = method with { Blocks = method.Blocks.SetItem(block.Id, block) };

        Validator(fakes).Validate(method);

        Assert.Equal(["index", "instruction 0", "instruction 1", "exit", "range"], fakes.Calls);
        Assert.Equal(method.Header.Instructions, fakes.Indexed.Single());
        Assert.Equal(2, fakes.MatchedIn.Count);
        Assert.All(fakes.MatchedIn, matched => Assert.Same(fakes.Built, matched));
        Assert.Same(fakes.Built, fakes.ExitsIn.Single());
        Assert.Same(fakes.Built, fakes.RangesIn.Single());
        Assert.Same(method, fakes.ExitsOf.Single());
        Assert.Equal((block, fakes.ExitInstruction), fakes.Ranged.Single());
    }

    [Fact]
    public void ABlockWhoseExitIsNoInstructionIsRangedWithoutOne()
    {
        var fakes = new Fakes { ExitInstruction = null };

        Validator(fakes).Validate(Method());

        Assert.Null(fakes.Ranged.Single().Exit);
    }

    [Fact]
    public void EveryBlockIsMatched()
    {
        var fakes = new Fakes();
        var method = Method();
        var first = method.Blocks[method.EntryBlock];
        var second = first with { Id = new(1) };
        method = method with { Blocks = method.Blocks.Add(second.Id, second) };

        Validator(fakes).Validate(method);

        Assert.Equal(2, fakes.Ranged.Count);
        Assert.Equal([first.Id, second.Id], fakes.Ranged.Select(item => item.Block.Id).Order(Comparer<New.StructuredBlockId>.Create((a, b) => a.Value.CompareTo(b.Value))));
    }

    [Fact]
    public void AnUnorderedSourceStopsBeforeAnythingIsMatched()
    {
        var fakes = new Fakes { Fail = "index" };

        Assert.Throws<NotSupportedException>(() => Validator(fakes).Validate(Method()));
        Assert.Equal(["index"], fakes.Calls);
    }

    [Theory]
    [InlineData("instruction 0")]
    [InlineData("exit")]
    public void AFailureOfOneMatchStopsTheOnesAfterIt(string failing)
    {
        var fakes = new Fakes { Fail = failing };
        var method = Method();
        var block = method.Blocks[method.EntryBlock] with { Instructions = [I(0, CilOperation.Nop)] };

        Assert.Throws<NotSupportedException>(() =>
            Validator(fakes).Validate(method with { Blocks = method.Blocks.SetItem(block.Id, block) }));

        Assert.DoesNotContain("range", fakes.Calls);
    }

    private static New.StructuredInstructionContractValidator Validator(Fakes fakes) => new(fakes, fakes, fakes, fakes);

    private sealed class Fakes :
        New.IStructuredSourceIndexer, New.IStructuredSourceInstructionMatcher, New.IStructuredExitMatcher, New.IStructuredBlockRangeMatcher
    {
        public string? Fail { get; init; }

        public CilInstruction? ExitInstruction { get; init; } = I(5, CilOperation.Return);

        public New.StructuredSourceIndex Built { get; } = StructuredContractFixtures.Index(I(0, CilOperation.Nop));

        public List<string> Calls { get; } = [];

        public List<ImmutableArray<CilInstruction>> Indexed { get; } = [];

        public List<New.StructuredSourceIndex> MatchedIn { get; } = [];

        public List<New.StructuredSourceIndex> ExitsIn { get; } = [];

        public List<New.StructuredMethod> ExitsOf { get; } = [];

        public List<New.StructuredSourceIndex> RangesIn { get; } = [];

        public List<(New.StructuredBlockDefinition Block, CilInstruction? Exit)> Ranged { get; } = [];

        public New.StructuredSourceIndex Index(ImmutableArray<CilInstruction> source)
        {
            Calls.Add("index");
            Indexed.Add(source);
            Throw("index");
            return Built;
        }

        void New.IStructuredSourceInstructionMatcher.Match(CilInstruction instruction, New.StructuredSourceIndex index)
        {
            Calls.Add($"instruction {instruction.Offset}");
            MatchedIn.Add(index);
            Throw($"instruction {instruction.Offset}");
        }

        CilInstruction? New.IStructuredExitMatcher.Match(New.StructuredBlockExit exit, New.StructuredMethod method, New.StructuredSourceIndex index)
        {
            Calls.Add("exit");
            ExitsIn.Add(index);
            ExitsOf.Add(method);
            Throw("exit");
            return ExitInstruction;
        }

        void New.IStructuredBlockRangeMatcher.Match(New.StructuredBlockDefinition block, CilInstruction? exitInstruction, New.StructuredSourceIndex index)
        {
            Calls.Add("range");
            RangesIn.Add(index);
            Ranged.Add((block, exitInstruction));
        }

        private void Throw(string call)
        {
            if (Fail == call)
            {
                throw new NotSupportedException();
            }
        }
    }
}
