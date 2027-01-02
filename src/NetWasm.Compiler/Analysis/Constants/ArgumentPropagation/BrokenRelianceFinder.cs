// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// Finds the calls that pass a method this reducer specialized a constant that no specialization of it saw: its body
// would read the wrong value, so the reducer missed a call when it specialized. A value not known proves nothing (a
// rewritten caller's call can be read with less than it was before), nor does an open method's. The first such value
// of a parameter speaks for it.
internal sealed class BrokenRelianceFinder(IParameterCallerReader callers) : IBrokenRelianceFinder
{
    private readonly IParameterCallerReader _callers = callers ?? throw new ArgumentNullException(nameof(callers));

    public ImmutableArray<BrokenReliance> Find(Dictionary<string, HashSet<ScalarConstant>?[]> relied, ManagedMethodBody[] bodies, bool[] open,
        HashSet<ScalarConstant>?[]?[] inputs, ImmutableArray<ConstantCallEvaluation>[] calls, int[]?[][] callTargets)
    {
        if (relied.Count == 0) return [];
        var broken = ImmutableArray.CreateBuilder<BrokenReliance>();
        for (var position = 0; position < bodies.Length; position++)
        {
            if (open[position] || inputs[position] is not { } passed ||
                !relied.TryGetValue(bodies[position].Method.CanonicalName, out var needed))
            {
                continue;
            }
            for (var index = 0; index < needed.Length && index < passed.Length; index++)
            {
                if (needed[index] is not { } seen || passed[index] is not { } values) continue;
                if (values.FirstOrDefault(value => !ArgumentFacts.WasSeen(seen, value)) is not { } value) continue;
                var name = bodies[position].Method.CanonicalName;
                var callers = _callers.Read(name, index, seen, bodies, open, inputs, calls, callTargets).ToLookup(static caller => caller.PassesSeen);
                broken.Add(new(name, index, [.. callers[false].Select(static caller => caller.Method)],
                    callers[true].ToImmutableDictionary(static caller => caller.Method, static caller => caller.Inlined),
                    $"The constant argument reducer specialized '{name}' on parameter {index} being one of [{string.Join(", ", seen)}], " +
                    $"and a call it did not see passes {value}: {Passers(bodies, calls, callTargets, position, index, value)}."));
            }
        }
        return broken.ToImmutable();
    }

    // The bodies whose calls to the callee pass the value for the parameter, for the backstop's message: where the call
    // the specialization missed is. A body that passes on one of its own parameters there is followed to its callers,
    // a few levels up.
    private static string Passers(ManagedMethodBody[] bodies, ImmutableArray<ConstantCallEvaluation>[] calls,
        int[]?[][] callTargets, int callee, int index, ScalarConstant value, int depth = 0)
    {
        var passers = new List<string>();
        for (var position = 0; position < calls.Length; position++)
        {
            for (var call = 0; call < calls[position].Length; call++)
            {
                if (callTargets[position][call] is not { } callees || !callees.Contains(callee)) continue;
                var evaluation = calls[position][call];
                if (index >= evaluation.Arguments.Length) continue;
                if (evaluation.Arguments[index] is { } argument && ArgumentFacts.Covers(value, argument))
                {
                    passers.Add($"'{bodies[position].Method.CanonicalName}' passes it");
                }
                else if (!evaluation.ForwardedParameters.IsDefault && evaluation.ForwardedParameters[index] is var parameter && parameter >= 0)
                {
                    passers.Add($"'{bodies[position].Method.CanonicalName}' passes on its parameter {parameter}" + (depth < 3
                        ? " (" + Passers(bodies, calls, callTargets, position, parameter, value, depth + 1) + ")"
                        : ""));
                }
            }
        }
        return passers.Count == 0 ? "no body's call passes it" : string.Join("; ", passers.Distinct(StringComparer.Ordinal));
    }
}
