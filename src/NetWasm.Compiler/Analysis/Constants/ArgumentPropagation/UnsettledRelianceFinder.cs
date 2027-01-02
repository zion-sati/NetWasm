// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// The call that passed a value no specialization saw can still be there when its argument can no longer be read, and then
// nothing else tells of it. It is where it was found, or in a method something was copied into since: one that had a copy of
// where it was found by then can have a second one, which the names of what was copied do not tell. Any other caller that
// made no such call and had nothing copied into it proves nothing: a rewritten caller's call can be read with less than it
// was before.
internal sealed class UnsettledRelianceFinder(IParameterCallerReader callers) : IUnsettledRelianceFinder
{
    private readonly IParameterCallerReader _callers = callers ?? throw new ArgumentNullException(nameof(callers));

    public ImmutableArray<BrokenReliance> Find(ImmutableArray<BrokenReliance> earlier, Dictionary<string, HashSet<ScalarConstant>?[]> relied,
        ManagedMethodBody[] bodies, bool[] open, HashSet<ScalarConstant>?[]?[] inputs, ImmutableArray<ConstantCallEvaluation>[] calls,
        int[]?[][] callTargets) =>
        [.. earlier.Where(broken => relied[broken.Method][broken.Parameter] is { } seen &&
            _callers.Read(broken.Method, broken.Parameter, seen, bodies, open, inputs, calls, callTargets).Any(caller => MayMakeIt(caller, broken)))];

    private static bool MayMakeIt(ParameterCaller caller, BrokenReliance broken) =>
        !caller.PassesSeen && !(broken.OtherCallers.TryGetValue(caller.Method, out var inlined) &&
            caller.Inlined.IsSubsetOf(inlined) && !caller.Inlined.Overlaps(broken.Passers));
}
