// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal sealed class CallResultLaneFinder(IStructResultClassifier classifier, IStructResultCallClassifier results,
    ICallResultReadPlanner reads) : ICallResultLaneFinder
{
    private readonly IStructResultClassifier _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
    private readonly IStructResultCallClassifier _results = results ?? throw new ArgumentNullException(nameof(results));
    private readonly ICallResultReadPlanner _reads = reads ?? throw new ArgumentNullException(nameof(reads));

    public CallResultLanePlan Find(StructuredMethod method, IReadOnlyDictionary<int, LocalReferences> references,
        IReadOnlySet<int> captured)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(references);
        ArgumentNullException.ThrowIfNull(captured);
        var calls = ImmutableDictionary.CreateBuilder<int, StructResultShape>();
        var stores = ImmutableHashSet.CreateBuilder<int>();
        var addresses = ImmutableHashSet.CreateBuilder<int>();
        var loads = ImmutableDictionary.CreateBuilder<int, (StructResultShape, int)>();
        var locals = ImmutableHashSet.CreateBuilder<int>();
        foreach (var block in method.Blocks.Values)
        {
            var instructions = block.Instructions;
            for (var index = 0; index + 1 < instructions.Length; index++)
            {
                if (instructions[index] is not
                    {
                        Operation: CilOperation.Call or CilOperation.CallVirtual,
                        Operand: CilOperand.MethodInstance { Value: var called }
                    } ||
                    called.Signature.ReturnSignatureType.StackKind != CliValueKind.ValueType ||
                    // An intrinsic or an import has an emitter of its own, which may use the call's temporary.
                    !_results.ReturnsByConvention(called) ||
                    _classifier.Classify(called.Signature.ReturnSignatureType) is not { } shape ||
                    instructions[index + 1].Operation != CilOperation.StoreLocal)
                {
                    continue;
                }
                var local = CilOperandReader.GetIndex(instructions[index + 1]);
                if (method.Header.LocalSignatureTypes[local].CanonicalName != called.Signature.ReturnSignatureType.CanonicalName ||
                    captured.Contains(local) ||
                    _reads.Plan(instructions, index, local, references[local].Count, shape) is not { IsEmpty: false } found)
                {
                    continue;
                }
                calls[instructions[index].Offset] = shape;
                stores.Add(instructions[index + 1].Offset);
                locals.Add(local);
                foreach (var read in found)
                {
                    addresses.Add(read.Address);
                    loads[read.Load] = (shape, read.Lane);
                }
            }
        }
        return calls.Count == 0
            ? CallResultLanePlan.Empty
            : new(calls.ToImmutable(), stores.ToImmutable(), addresses.ToImmutable(), loads.ToImmutable(), locals.ToImmutable());
    }
}
