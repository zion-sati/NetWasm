// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Guards;

// Allows a class test for each recorded call that still dispatches, and asks for its method to be optimized again. A call all of
// whose receivers run one method may have been named for it (OneMethodCallProgramReducer): it is inlined without a test, and
// one would only copy the code that uses the result. So this runs when nothing is left to name.
//
// Writing a test and what it opens renumbers the body, where the flow's later builds find only the admissions of the method's own
// calls. So, as for naming, a method gets no test where a call that an inlined body brought still depends on its receivers, nor
// a call that may run a method with such calls.
internal sealed class ClassTestProgramReducer(
    IReceiverDependentCallClassifier receiverDependentCalls,
    IDispatchingMethodCollector dispatching,
    ClassTestChoices choices) : IReachableProgramReducer
{
    private readonly IReceiverDependentCallClassifier _receiverDependentCalls =
        receiverDependentCalls ?? throw new ArgumentNullException(nameof(receiverDependentCalls));
    private readonly IDispatchingMethodCollector _dispatching = dispatching ?? throw new ArgumentNullException(nameof(dispatching));
    private readonly ClassTestChoices _choices = choices ?? throw new ArgumentNullException(nameof(choices));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        var dispatching = _dispatching.Collect(program);
        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        foreach (var method in program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(static body => body.Method.CanonicalName, StringComparer.Ordinal))
        {
            var name = method.Method.CanonicalName;
            var testable = new List<long>();
            var loses = false;
            foreach (var instruction in method.Body.Instructions)
            {
                if (instruction.Operation is not (CilOperation.CallVirtual or CilOperation.Call or CilOperation.LoadVirtualFunction) ||
                    !program.DispatchCallSites.TryGetValue($"{name}@{instruction.Offset:x8}", out var site))
                {
                    continue;
                }
                if (instruction.CallSite <= 0) loses |= _receiverDependentCalls.DependsOnReceivers(site.Declaration);
                else if (site.Targets.All(target => !dispatching.Contains(target.Method.CanonicalName))) testable.Add(instruction.CallSite);
            }
            if (loses) continue;
            var chosen = false;
            foreach (var call in testable) chosen |= _choices.Choose(name, call);
            if (chosen) result.Add(name, method.Body with { OptimizesAgain = true });
        }
        return result.ToImmutable();
    }
}
