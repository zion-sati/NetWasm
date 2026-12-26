// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// The values each target's direct callers pass for each parameter: a set of constants, or null where a caller
// passes anything else or a parameter of an open method (one called other than directly). A caller that passes on
// its own parameter passes what that parameter holds, so the sets grow until none does. A method's calls that pass
// on its parameters are taken up again only when one of its own parameters' sets grows: each set only grows, or
// gives up once, so the work is bounded by the forwarding calls times the values a parameter can hold, not by the
// program's size times the longest chain of forwarding calls. Each call reaches the callees reached[position] lists
// for it, found when its body's calls were collected; an open callee's inputs are never read, so it is passed
// nothing.
internal sealed class ParameterInputSolver : IParameterInputSolver
{
    // More values than this are not worth tracking: a switch over them keeps most of its cases.
    internal const int MaximumValues = 64;

    public HashSet<ScalarConstant>?[]?[] Solve(ImmutableArray<ConstantCallEvaluation>[] calls, int[]?[][] reached, bool[] open)
    {
        var inputs = new HashSet<ScalarConstant>?[]?[calls.Length];
        var forwards = new List<Forward>?[calls.Length];
        for (var position = 0; position < calls.Length; position++)
        {
            var evaluations = calls[position];
            for (var index = 0; index < evaluations.Length; index++)
            {
                if (reached[position][index] is not { } callees) continue;
                foreach (var callee in callees)
                {
                    if (!open[callee]) Pass(position, evaluations[index], callee);
                }
            }
        }
        var callers = new HashSet<ScalarConstant>?[]?[calls.Length];
        var pending = new Queue<int>();
        var queued = new bool[calls.Length];
        for (var position = 0; position < calls.Length; position++)
        {
            callers[position] = open[position] ? null : inputs[position];
            if (forwards[position] is null) continue;
            pending.Enqueue(position);
            queued[position] = true;
        }
        while (pending.TryDequeue(out var position))
        {
            queued[position] = false;
            var caller = callers[position];
            foreach (var forward in forwards[position]!)
            {
                var known = forward.Known;
                if (known[forward.Index] is not { } values) continue;
                var grew = false;
                if (caller?[forward.Parameter] is not { } passed)
                {
                    known[forward.Index] = null;
                    grew = true;
                }
                else
                {
                    foreach (var constant in passed)
                    {
                        if (!ArgumentFacts.Join(values, constant)) continue;
                        grew = true;
                        if (!Bounded(known, forward.Index, values)) break;
                    }
                }
                // A callee that passes none of its parameters on has nothing to carry further.
                if (grew && forwards[forward.Callee] is not null && !queued[forward.Callee])
                {
                    queued[forward.Callee] = true;
                    pending.Enqueue(forward.Callee);
                }
            }
        }
        return inputs;

        // What one call passes one of its callees, whose inputs are made the first time a call reaches it, with one set
        // per argument.
        void Pass(int position, ConstantCallEvaluation call, int callee)
        {
            var known = inputs[callee];
            if (known is null)
            {
                inputs[callee] = known = new HashSet<ScalarConstant>?[call.Arguments.Length];
                for (var index = 0; index < known.Length; index++) known[index] = [];
            }
            if (known.Length != call.Arguments.Length) throw new InvalidOperationException("Incoming calls disagree on their target signature.");
            for (var index = 0; index < known.Length; index++)
            {
                if (call.Arguments[index] is { } constant && known[index] is { } values)
                {
                    if (ArgumentFacts.Join(values, constant)) Bounded(known, index, values);
                }
                else if (call.Arguments[index] is null && Forwarded(call, index) < 0) known[index] = null;
                if (Forwarded(call, index) is var parameter && parameter >= 0)
                    (forwards[position] ??= []).Add(new(parameter, known, index, callee));
            }
        }

        static int Forwarded(ConstantCallEvaluation call, int index) =>
            call.ForwardedParameters.IsDefault ? -1 : call.ForwardedParameters[index];

        // Gives up on the parameter past MaximumValues; false once given up.
        static bool Bounded(HashSet<ScalarConstant>?[] known, int index, HashSet<ScalarConstant> values)
        {
            if (values.Count <= MaximumValues) return true;
            known[index] = null;
            return false;
        }
    }

    // A call's argument that passes on its caller's parameter: the parameter, the callee's values for the argument, and
    // the callee's place in bodies.
    private readonly record struct Forward(int Parameter, HashSet<ScalarConstant>?[] Known, int Index, int Callee);
}
