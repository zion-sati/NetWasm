// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests.RootPublication;

// A call at offset 0 taking two (int, int) pairs, the second from lanes: a static call passing temporary 7's lanes
// 50 and 51, or an instance call (its receiver below the pairs) forwarding argument 2's parameters from 3; a root
// of each pair's field at offset 4.
internal static class LaneArgumentCalls
{
    public static (MethodEmissionContext Context, MethodInstanceModel Call, CliValueKind[] Stack, RootSource[] Roots) Build(bool forwarded)
    {
        var pair = CliTypeIdentity.Named(new AssemblyIdentity("RootPublicationTests"), "Test", "Pair", true);
        var int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var shape = new StructResultShape(pair, [new(0, 4, int32, CliValueKind.I4), new(4, 4, int32, CliValueKind.I4)], 8);
        var program = new FakeProgram();
        var signature = new MethodSignatureModel(CliValueKind.Void, [CliValueKind.ValueType, CliValueKind.ValueType]);
        var definition = program.GetMethod(EntryKey) with { IsStatic = !forwarded, Signature = signature };
        var instance = new MethodInstanceModel(definition, pair, [], signature);
        var receiver = forwarded ? 1 : 0;
        CliValueKind[] stack = forwarded
            ? [CliValueKind.ManagedReference, CliValueKind.ValueType, CliValueKind.ValueType]
            : [CliValueKind.ValueType, CliValueKind.ValueType];
        RootSource[] roots =
            [new(RootSourceKind.EvaluationStack, receiver, 4), new(RootSourceKind.EvaluationStack, receiver + 1, 4)];
        var context = CreateMethodEmissionContext();
        context = forwarded
            ? context with
            {
                ForwardedFieldArguments = ImmutableDictionary<(int, int), int>.Empty.Add((0, 2), 2),
                InPlaceFieldArguments = ImmutableDictionary<int, FieldArgument>.Empty.Add(2, new(shape, FirstParameter: 3)),
            }
            : context with
            {
                ArgumentLanes = ArgumentLanePlan.Empty with
                {
                    Locals = ImmutableDictionary<int, StructResultShape>.Empty.Add(7, shape),
                    Arguments = ImmutableDictionary<(int, int), int>.Empty.Add((0, 1), 7),
                },
                ArgumentLaneLocals = ImmutableDictionary<int, ImmutableArray<int>>.Empty.Add(7, [50, 51]),
            };
        return (context, instance, stack, roots);
    }

    public static InstructionEmissionRequest Request(
        (MethodEmissionContext Context, MethodInstanceModel Call, CliValueKind[] Stack, RootSource[] Roots) call,
        CilOperation operation = CilOperation.Call) =>
        CreateInstructionRequest(operation, call.Stack, new CilOperand.MethodInstance(call.Call), call.Context);
}
