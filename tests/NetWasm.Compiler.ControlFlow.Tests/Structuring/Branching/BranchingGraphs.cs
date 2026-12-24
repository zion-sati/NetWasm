// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.Branching;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.Branching;

// A chain of three conditions, each block by its label: c0 goes on to c1 when true and to its body b0 when not; c1 to its
// body b1, which returns, when true and to c2 when not; c2 to b2 when true and to end when not. b0, b2 and end reach join.
internal static class BranchingGraphs
{
    internal static Il Chain(string bodyTarget = "join")
    {
        var il = new Il();
        Condition("c0", "c1");
        Body("b0", bodyTarget);
        Condition("c1", "b1");
        Condition("c2", "b2");
        Body("end", "join");
        il.Label("b1");
        il.Emit(CilOperation.LoadInt32, 1);
        il.Emit(CilOperation.Return);
        Body("b2", "join");
        il.Label("join");
        il.Emit(CilOperation.LoadInt32, 2);
        il.Emit(CilOperation.Return);
        return il;

        void Condition(string label, string target)
        {
            il.Label(label);
            il.Emit(CilOperation.LoadArgument, new CilOperand.Index(0));
            il.Emit(CilOperation.BranchIfTrue, target);
        }

        void Body(string label, string target)
        {
            il.Label(label);
            il.Emit(CilOperation.Nop);
            il.Emit(CilOperation.Branch, target);
        }
    }

    internal static ControlFlowStructuringState State(Il il) => new(Validate(il.Body()));

    internal static int Block(ControlFlowStructuringState state, Il il, string label) =>
        state.Graph.GetBlockAtOffset(il.Offset(label)).Index;

    // The successors as the graph lists them, the true arm first; none when the block has one or none.
    internal static ConditionalArms? Arms(ControlFlowGraph graph, int block) =>
        graph.Successors[block] is [var first, var second] ? new(first, second) : null;
}
