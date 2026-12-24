// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.GuardedDivisors;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.GuardedDivisors.GuardedFixtures;

namespace NetWasm.Compiler.Tests.Analysis.GuardedDivisors;

using Code = (CilOperation Operation, CilOperand? Operand);
using Slot = (bool Argument, int Index);

// Bodies of two int32 arguments and one int32 local whose instruction offsets are their positions, so a branch target is the
// position of the instruction it goes to, and the graphs, dominator trees and numberings built from them.
internal static class GuardedFixtures
{
    private static readonly AssemblyIdentity Assembly = new("guarded-fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);

    public static readonly CliTypeIdentity CaughtType = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);

    // 0 ldarg.0; 1 brfalse 6 ends block 0; block 1 is 2 to 5 (the division at 4 of argument 1 by argument 0); block 2 is 6 to 7.
    public static Code[] Guarded =>
    [
        Argument(0), Branch(CilOperation.BranchIfFalse, 6), Argument(1), Argument(0), I(CilOperation.Divide), I(CilOperation.Return),
        Constant(0), I(CilOperation.Return),
    ];

    public static Code I(CilOperation operation, CilOperand? operand = null) => (operation, operand);

    public static Code Argument(int index) => (CilOperation.LoadArgument, new CilOperand.Index(index));

    public static Code Local(int index) => (CilOperation.LoadLocal, new CilOperand.Index(index));

    public static Code Store(CilOperation operation, int index) => (operation, new CilOperand.Index(index));

    public static Code Branch(CilOperation operation, int target) => (operation, new CilOperand.BranchTarget(target));

    public static Code Constant(int value) => (CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    public static ControlFlowGraph Graph(Code[] code, params CilExceptionRegion[] regions)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Probe", true,
            new MethodSignatureModel(Int32, [Int32, Int32]), 1);
        var body = new CilMethodBody(method, 8, [CliValueKind.I4],
            [.. code.Select(static (instruction, index) =>
                new CilInstruction(index, index + 1, instruction.Operation, instruction.Operand ?? new CilOperand.None()))])
        {
            LocalSignatureTypes = [Int32],
            ExceptionRegions = [.. regions],
        };
        return new ControlFlowGraphBuilderFactory().Create().Build(body);
    }

    public static ValidatedControlFlowGraph Validated(ControlFlowGraph graph) =>
        new(graph, StackDictionary.Empty, StackDictionary.Empty);

    public static IControlFlowDominanceAnalyzer Dominance() => new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());

    public static DominatorTree Tree(ControlFlowGraph graph) =>
        Dominance().Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);

    public static DominatorNumbering Numbering(ControlFlowGraph graph) => new DominatorTreeNumberer().Number(graph, Tree(graph));

    // The offsets at which the blocks of a set start.
    public static int[] Starts(ControlFlowGraph graph, IEnumerable<int> blocks) =>
        [.. blocks.Select(block => graph.Blocks[block].StartOffset).Order()];
}
