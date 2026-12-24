// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.Receivers;

internal static class ReceiverGraphs
{
    public static readonly AssemblyIdentity Assembly = new("ReceiverFixture");
    public static readonly CliTypeIdentity Box = CliTypeIdentity.Named(Assembly, "Test", "Box", isValueType: false);
    public static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Test", "Pair", isValueType: true);

    public static MethodInstanceModel Method(CliTypeIdentity owner, string name = "M", bool isStatic = false,
        params CliValueKind[] parameters)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void, parameters);
        return new(new MethodDefinitionModel(new EntityKey(Assembly, 0x06000001), new EntityKey(Assembly, 0x02000001), name,
            isStatic, signature, 1), owner, [], signature);
    }

    public static CilInstruction At(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    public static CilMethodBody Body((CilOperation Operation, CilOperand? Operand)[] code,
        params CilExceptionRegion[] regions) =>
        new(Method(Box).Definition, 4, [CliValueKind.ManagedReference],
            [.. code.Select((instruction, offset) => At(offset, instruction.Operation, instruction.Operand))])
        {
            ExceptionRegions = [.. regions],
        };

    public static ControlFlowGraph Graph((CilOperation Operation, CilOperand? Operand)[] code, params CilExceptionRegion[] regions) =>
        new ControlFlowGraphBuilderFactory().Create().Build(Body(code, regions));

    // The graph with these instructions' entry stacks; an offset left out has none.
    public static ValidatedControlFlowGraph Validated(ControlFlowGraph graph,
        Dictionary<int, ImmutableArray<CliValueKind>> stacks) =>
        new(graph, graph.Blocks.ToImmutableDictionary(block => block.Index, _ => ImmutableArray<CliValueKind>.Empty),
            stacks.ToImmutableDictionary());

    public static int BlockAt(ControlFlowGraph graph, int offset) =>
        graph.Blocks.Single(block => block.Instructions.Any(instruction => instruction.Offset == offset)).Index;
}
