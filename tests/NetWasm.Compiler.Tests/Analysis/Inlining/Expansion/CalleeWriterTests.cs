// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Inlining.Expansion;
using NetWasm.Compiler.Analysis.Inlining.Forwarding;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Expansion;

// `ldarg 0; brtrue 3; ret; 3: nop; ret` as the callee: the entry writer leaves one instruction before it. The nop is not copied,
// and the branch to it lands on what follows it.
public sealed class CalleeWriterTests
{
    private static readonly ManagedInliningPlan Callee = Plan(Instance("Callee", true, Integer), Body([],
    [
        I(0, CilOperation.LoadArgument, Local(0)), I(1, CilOperation.BranchIfTrue, Target(3)), I(2, CilOperation.Return),
        I(3, CilOperation.Nop), I(4, CilOperation.Return),
    ]));

    private readonly Instructions _instructions = new();
    private readonly Regions _regions = new();

    // The return in the middle branches past the callee; the last one falls out of it.
    [Fact]
    public void ReturnsBranchToTheCodeAfterTheCall()
    {
        var output = ExpansionShapes.Output();
        new CalleeWriter(new Entry(), _instructions, _regions).Write(ExpansionShapes.Inlined(Callee), output);

        Assert.Equal(["Pop", "LoadArgument", "BranchIfTrue", "Branch 4"], Text(output));
        Assert.Equal([(0, 1), (1, 2), (2, 3), (3, 4), (4, 4), (5, 4)], _instructions.Offsets);
        Assert.Equal(new CalleeLocals(3, 4), _instructions.Locals);
    }

    // The callee's regions are imported where its instructions land. Its nops stay with them: one may be all a block holds.
    [Fact]
    public void TheCalleesRegionsAreImported()
    {
        var region = new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 2, 2, 1, null, null);
        var output = ExpansionShapes.Output();

        new CalleeWriter(new Entry(), _instructions, _regions).Write(
            ExpansionShapes.Inlined(Callee with { Body = Callee.Body with { ExceptionRegions = [region] } }), output);

        Assert.Equal(["Pop", "LoadArgument", "BranchIfTrue", "Branch 5", "Nop"], Text(output));
        Assert.Equal([region], _regions.Imported);
        Assert.Equal((new CalleeLocals(3, 4), 1, 5), (_regions.Locals, _regions.Offsets![0], _regions.Offsets[5]));
    }

    // A try region after the call is entered from the nop before it.
    [Fact]
    public void ANopSeparatesTheReturnsFromATryRegion()
    {
        var output = ExpansionShapes.Output();
        new CalleeWriter(new Entry(), _instructions, _regions).Write(ExpansionShapes.Inlined(Callee) with { TryFollows = true }, output);

        Assert.Equal(["Pop", "LoadArgument", "BranchIfTrue", "Branch 4", "Nop"], Text(output));
        Assert.Equal(ExpansionShapes.Made(CilOperation.Nop), ExpansionShapes.Written(output)[^1]);
    }

    [Theory]
    [InlineData(null, "LoadLocal")]
    [InlineData(6, "Branch 4")]
    public void AConstructedValueIsPushedUnlessItsStoreWasReplaced(int? store, string last)
    {
        var output = ExpansionShapes.Output();
        new CalleeWriter(new Entry(), _instructions, _regions).Write(
            ExpansionShapes.Inlined(Callee, instance: new ConstructedInstance(2, store)), output);

        Assert.Equal(last, Text(output)[^1]);
        if (store is null) Assert.Equal(Local(2), ExpansionShapes.Written(output)[^1].Operand);
    }

    // Each return is a copy of the caller's code after the call.
    [Fact]
    public void AContinuationIsCopiedToEachReturn()
    {
        var output = ExpansionShapes.Output();
        CilInstruction[] suffix = [I(8, CilOperation.LoadNull), I(9, CilOperation.Return)];
        new ContinuedCalleeWriter(new Entry(), _instructions).Write(
            ExpansionShapes.Inlined(Callee) with { Continuation = new([.. suffix], 9) }, output);

        Assert.Equal(["Pop", "LoadArgument", "BranchIfTrue", "LoadNull", "Return", "LoadNull", "Return"], Text(output));
        Assert.Equal(suffix, ExpansionShapes.Written(output)[^2..]);
        Assert.Equal([(0, 1), (1, 2), (2, 3), (3, 5), (4, 5), (5, 7)], _instructions.Offsets);
    }

    [Fact]
    public void TheyNeedTheirInputs()
    {
        var call = ExpansionShapes.Inlined(Callee);
        ICalleeWriter[] writers = [new CalleeWriter(new Entry(), _instructions, _regions), new ContinuedCalleeWriter(new Entry(), _instructions)];
        Assert.All(writers, writer =>
        {
            Assert.Throws<ArgumentNullException>(() => writer.Write(null!, ExpansionShapes.Output()));
            Assert.Throws<ArgumentNullException>(() => writer.Write(call, null!));
        });
        Assert.Throws<ArgumentNullException>(() => writers[1].Write(call, ExpansionShapes.Output()));
    }

    private sealed class Regions : ICalleeRegionImporter
    {
        internal ImmutableArray<CilExceptionRegion> Imported { get; private set; }

        internal CalleeLocals Locals { get; private set; }

        internal IReadOnlyDictionary<int, int>? Offsets { get; private set; }

        public void Import(
            ImmutableArray<CilExceptionRegion> regions, CalleeLocals locals, IReadOnlyDictionary<int, int> offsets, InliningOutput output) =>
            (Imported, Locals, Offsets) = (regions, locals, offsets);
    }

    private static string[] Text(InliningOutput output) => [.. ExpansionShapes.Written(output).Select(static instruction =>
        instruction is { Operation: CilOperation.Branch, Operand: CilOperand.BranchTarget target }
            ? $"Branch {target.Offset}"
            : instruction.Operation.ToString())];

    private sealed class Entry : ICalleeEntryWriter
    {
        public CalleeLocals Write(InlinedCall call, InliningOutput output)
        {
            output.Add(I(-1, CilOperation.Pop));
            return new(3, 4);
        }
    }

    private sealed class Instructions : ICalleeInstructionRewriter
    {
        internal (int, int)[] Offsets { get; private set; } = [];

        internal CalleeLocals Locals { get; private set; }

        public CilInstruction Rewrite(
            CilInstruction instruction, InlinedCall call, CalleeLocals locals, IReadOnlyDictionary<int, int> offsets)
        {
            Offsets = [.. offsets.Select(static pair => (pair.Key, pair.Value)).Order()];
            Locals = locals;
            return instruction;
        }
    }
}
