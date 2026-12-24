// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.DeadValues;

// Records in each body the effect-free methods it calls directly (EffectFreeMethodFinder, DirectCallReader) as
// CilMethodBody.EffectFreeCallees and has the body optimized again, so the dead value and dead loop passes may drop such
// a call whose result nothing reads, as LLVM's dead code elimination drops a call to a function it inferred has no
// effect. A body changes only when it calls an effect-free method its set does not name yet: a call the optimizer
// dropped leaves a name its set no longer needs, which does no harm, and recording it would cost a round for nothing.
// A name stays true for the rest of the compile: an effect-free body computes only on its locals, arguments and
// constants (InstructionEffectClassifier's None) and calls only other effect-free methods, none of which a later fact
// about the program changes, and a later rewrite of it keeps what it computes.
// Removing a call reaches nothing new, so the change shares its round with the other optimizations.
internal sealed class EffectFreeCallProgramReducer(IEffectFreeMethodFinder finder, IDirectCallReader directCalls) : IReachableProgramReducer
{
    private readonly IEffectFreeMethodFinder _finder = finder ?? throw new ArgumentNullException(nameof(finder));
    private readonly IDirectCallReader _directCalls = directCalls ?? throw new ArgumentNullException(nameof(directCalls));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        var methods = program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(static body => body.Method.CanonicalName).ToList();
        var free = _finder.Find(methods);
        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        if (free.IsEmpty) return result.ToImmutable();
        foreach (var method in methods)
        {
            var body = method.ControlFlow.Graph.MethodBody;
            var called = body.Instructions
                .Select(instruction => _directCalls.Read(instruction)?.CanonicalName)
                .OfType<string>()
                .Where(free.Contains)
                .ToImmutableHashSet(StringComparer.Ordinal);
            if (called.IsSubsetOf(body.EffectFreeCallees)) continue;
            result.Add(method.Method.CanonicalName, body with
            {
                EffectFreeCallees = body.EffectFreeCallees.Union(called),
                OptimizesAgain = true,
            });
        }
        return result.ToImmutable();
    }
}
