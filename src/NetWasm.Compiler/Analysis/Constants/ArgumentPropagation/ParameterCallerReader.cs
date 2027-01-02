// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// A call that passes on its caller's parameter passes what that holds. One whose argument is not known does not pass a
// value seen, for all that can be told.
internal sealed class ParameterCallerReader : IParameterCallerReader
{
    public ImmutableArray<ParameterCaller> Read(string method, int parameter, HashSet<ScalarConstant> seen, ManagedMethodBody[] bodies, bool[] open,
        HashSet<ScalarConstant>?[]?[] inputs, ImmutableArray<ConstantCallEvaluation>[] calls, int[]?[][] callTargets)
    {
        var callee = Array.FindIndex(bodies, body => body.Method.CanonicalName == method);
        var callers = ImmutableArray.CreateBuilder<ParameterCaller>();
        for (var caller = 0; caller < calls.Length; caller++)
        {
            bool? passesSeen = null;
            for (var call = 0; call < calls[caller].Length; call++)
            {
                if (callTargets[caller][call] is { } callees && callees.Contains(callee))
                    passesSeen = passesSeen != false && PassesSeen(caller, calls[caller][call]);
            }
            if (passesSeen is { } seenOnly) callers.Add(new(bodies[caller].Method.CanonicalName, bodies[caller].Body.InlinedMethods, seenOnly));
        }
        return callers.ToImmutable();

        bool PassesSeen(int caller, ConstantCallEvaluation call)
        {
            // A delegate's target can take other parameters than the call passes.
            if (parameter >= call.Arguments.Length) return false;
            if (call.Arguments[parameter] is { } value) return ArgumentFacts.WasSeen(seen, value);
            if (open[caller] || call.ForwardedParameters.IsDefault) return false;
            var passedOn = call.ForwardedParameters[parameter];
            if (passedOn < 0) return false;
            // A caller no call reaches passes nothing.
            return inputs[caller] is not { } held || held[passedOn] is { } values && values.All(one => ArgumentFacts.WasSeen(seen, one));
        }
    }
}
