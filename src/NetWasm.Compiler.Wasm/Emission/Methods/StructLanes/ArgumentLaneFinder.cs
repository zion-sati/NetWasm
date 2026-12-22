// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal sealed class ArgumentLaneFinder(IStructResultClassifier classifier, IStructConventionCallClassifier calls,
    IArgumentProducerFinder producers, ITemporaryLanePlanner temporaries) : IArgumentLaneFinder
{
    private readonly IStructResultClassifier _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
    private readonly IStructConventionCallClassifier _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IArgumentProducerFinder _producers = producers ?? throw new ArgumentNullException(nameof(producers));
    private readonly ITemporaryLanePlanner _temporaries = temporaries ?? throw new ArgumentNullException(nameof(temporaries));

    public ArgumentLanePlan Find(StructuredMethod method, IReadOnlyDictionary<int, LocalReferences> references,
        IReadOnlySet<int> captured)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(references);
        ArgumentNullException.ThrowIfNull(captured);
        var locals = ImmutableDictionary.CreateBuilder<int, StructResultShape>();
        var addresses = ImmutableHashSet.CreateBuilder<int>();
        var stores = ImmutableDictionary.CreateBuilder<int, (int, int)>();
        var clears = ImmutableDictionary.CreateBuilder<int, int>();
        var wholeLoads = ImmutableDictionary.CreateBuilder<int, int>();
        var arguments = ImmutableDictionary.CreateBuilder<(int, int), int>();
        foreach (var block in method.Blocks.Values)
        {
            var instructions = block.Instructions;
            for (var call = 0; call < instructions.Length; call++)
            {
                if (instructions[call] is not
                    {
                        Operation: CilOperation.Call or CilOperation.CallVirtual,
                        Operand: CilOperand.MethodInstance { Value: var called }
                    } ||
                    !_calls.CallsBody(called))
                {
                    continue;
                }
                var parameters = called.Signature.ParameterSignatureTypes;
                var receiver = called.Definition.IsStatic ? 0 : 1;
                var count = parameters.Length + receiver;
                for (var argument = receiver; argument < count; argument++)
                {
                    if (_producers.Find(instructions, call, count - 1 - argument) is not { } at ||
                        instructions[at].Operation != CilOperation.LoadLocal)
                    {
                        continue;
                    }
                    var parameter = parameters[argument - receiver];
                    var local = CilOperandReader.GetIndex(instructions[at]);
                    if (StructParameters.Shape(_classifier, parameter) is not { } shape ||
                        method.Header.LocalSignatureTypes[local].CanonicalName != parameter.CanonicalName ||
                        locals.ContainsKey(local) || captured.Contains(local) || references[local].Block != block.Id ||
                        _temporaries.Plan(instructions, local, at, call, shape) is not { } planned)
                    {
                        continue;
                    }
                    locals[local] = shape;
                    addresses.UnionWith(planned.Addresses);
                    foreach (var (store, lane) in planned.Stores) stores[store] = (local, lane);
                    clears[planned.Clear] = local;
                    wholeLoads[instructions[at].Offset] = local;
                    arguments[(instructions[call].Offset, argument)] = local;
                }
            }
        }
        return locals.Count == 0
            ? ArgumentLanePlan.Empty
            : new(locals.ToImmutable(), addresses.ToImmutable(), stores.ToImmutable(), clears.ToImmutable(),
                wholeLoads.ToImmutable(), arguments.ToImmutable());
    }
}
