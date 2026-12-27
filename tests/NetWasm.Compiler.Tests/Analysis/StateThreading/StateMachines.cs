// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading;

// The bodies the state threading tests share, and the threader as the compiler composes it.
internal static class StateMachines
{
    public static CilMethodBody Zeroed(this IntegerCode code, int locals = 3) =>
        code.Body([.. Enumerable.Repeat(CliValueKind.I4, locals)]) with { InitializesLocals = true };

    // switch (value on the stack) { case 0: goto labels[0]; ... } as the decoder lowers it, falling into the default.
    public static IntegerCode Switch(this IntegerCode code, string name, params string[] labels)
    {
        for (var index = 0; index < labels.Length; index++)
        {
            if (index > 0) code.Label($"{name}{index}");
            code.Op(CilOperation.Duplicate).Ld(index).Go(CilOperation.BranchIfNotEqual, $"{name}{index + 1}")
                .Op(CilOperation.Pop).Go(CilOperation.Branch, labels[index]);
        }
        return code.Label($"{name}{labels.Length}").Op(CilOperation.Pop);
    }

    public static LocalStateThreader Threader(int growth = 64, IHandledLocalFinder? leftOut = null, ICountingStoreFinder? counting = null) => LocalStateThreaderFactory.Create(
        new ControlFlowGraphBuilderFactory().Create(), new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()),
        OperandCalledMethodResolver.Instance, growth, leftOut ?? new HandledLocalFinder(new HandlerCodeReader()), counting ?? new NoCountingStores());

    // Threads the body, checks that the result is valid and that both return the same for every pair of small arguments.
    public static CilMethodBody AssertEquivalent(CilMethodBody body, int growth = 64, ICountingStoreFinder? counting = null)
    {
        IntegerCode.Validate(body);
        var threaded = Threader(growth, counting: counting).Rewrite(body);
        IntegerCode.Validate(threaded);
        for (var a = -1; a < 6; a++)
        {
            for (var b = -1; b < 6; b++)
            {
                Assert.Equal(IntegerCode.Run(body, a, b, 3), IntegerCode.Run(threaded, a, b, 3));
            }
        }
        return threaded;
    }

    public static bool Uses(CilMethodBody body, int local) => body.Instructions.Any(instruction =>
        instruction.Operation is CilOperation.LoadLocal or CilOperation.StoreLocal &&
        ((CilOperand.Index)instruction.Operand).Value == local);

    // Blocks go once everything they lead to is gone; a loop's never do.
    public static bool HasLoop(CilMethodBody body)
    {
        var graph = Graph(body);
        var left = graph.ReachableBlocks.ToHashSet();
        while (left.RemoveWhere(block => !graph.Successors[block].Any(left.Contains)) > 0)
        {
        }
        return left.Count > 0;
    }

    public static ControlFlowGraph Graph(CilMethodBody body) => new ControlFlowGraphBuilderFactory().Create().Build(body);
}
