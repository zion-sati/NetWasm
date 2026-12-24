// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.CompositeFormats;
using NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Reachability.ImportReading;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats.ConstantFormats;

// Straight-line or branching bodies with the height of the stack each instruction is reached with, so the real origin
// analysis says which instruction pushed each value. A call takes the whole stack and returns a value.
internal static class FormatFixtures
{
    public static readonly CliTypeIdentity AnyReference = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);

    public static (CilOperation, CilOperand, int) Text(string value, int height) =>
        (CilOperation.LoadString, new CilOperand.UserString(value), height);

    public static (CilOperation, CilOperand, int) Null(int height) => (CilOperation.LoadNull, new CilOperand.None(), height);

    public static (CilOperation, CilOperand, int) Int(int value, int height) =>
        (CilOperation.LoadInt32, new CilOperand.ConstantI4(value), height);

    public static (CilOperation, CilOperand, int) Op(CilOperation operation, int height) =>
        (operation, new CilOperand.None(), height);

    public static (CilOperation, CilOperand, int) Box(CliTypeIdentity type, int height) =>
        (CilOperation.Box, new CilOperand.TypeIdentity(type), height);

    public static (CilOperation, CilOperand, int) Array(CliTypeIdentity type, int height) =>
        (CilOperation.NewArray, new CilOperand.TypeIdentity(type), height);

    public static (CilOperation, CilOperand, int) Jump(CilOperation operation, int target, int height) =>
        (operation, new CilOperand.BranchTarget(target), height);

    public static CliTypeIdentity Element => CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, false);

    public static CompositeFormatScan Scan(int[] calls, params (CilOperation Operation, CilOperand Operand, int Height)[] code)
    {
        var body = new CilMethodBody(
            ImportFixtures.Method(1, "Run", MethodSignatureModel.Create(CliValueKind.Void)), 16, [],
            [.. code.Select((instruction, offset) =>
                new CilInstruction(offset, offset + 1, instruction.Operation, instruction.Operand))]);
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var validated = new ValidatedControlFlowGraph(
            graph,
            graph.Blocks.ToImmutableDictionary(block => block.Index, block => Stack(code[block.StartOffset].Height)),
            body.Instructions.ToImmutableDictionary(instruction => instruction.Offset,
                instruction => Stack(code[instruction.Offset].Height)));
        var origins = new StackSlotOriginAnalyzer(new PushedValueCounter(new Calls(calls.ToDictionary(offset => offset,
            offset => Call(code[offset].Height))))).Analyze(validated);
        return new(body, validated, origins);

        static ImmutableArray<CliValueKind> Stack(int height) =>
            [.. Enumerable.Repeat(CliValueKind.ManagedReference, height)];
    }

    private static MethodInstanceModel Call(int arguments) => ImportFixtures.Instance(ImportFixtures.Method(2, "Format",
        MethodSignatureModel.Create(CliValueKind.ManagedReference,
            [.. Enumerable.Repeat(CliValueKind.ManagedReference, arguments)])));

    private sealed class Calls(Dictionary<int, MethodInstanceModel> calls) : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => calls.GetValueOrDefault(instruction.Offset);
    }
}
