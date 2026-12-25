// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;

// Each such call's targets (its dispatch site's, or the method it binds) are known: every target that is not lowered gets
// RuntimeAsync.DeclineDirect as its first instruction, and a call with a target that cannot be given one, or with no
// lowered target to take it, keeps a Normal call, its request replaced by a nop. A declined target or a dropped request is
// not rewritten again. An analysis held to a whole program's answers (IProgramFactRecorder.Held) keeps the requests of a
// method that kept one there, though no lowered override it reaches would take them, as long as each of its targets can
// decline.
internal sealed class DirectRequestPlanner(
    IVirtualCallTargetFinder targets,
    IDeclinableMethodProver declinable,
    IProgramFactRecorder facts) : IDirectRequestPlanner
{
    private readonly IVirtualCallTargetFinder _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly IDeclinableMethodProver _declinable = declinable ?? throw new ArgumentNullException(nameof(declinable));
    private readonly IProgramFactRecorder _facts = facts ?? throw new ArgumentNullException(nameof(facts));

    public DirectRequestPlan Plan(ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        var bodies = program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(body => body.Method.CanonicalName, StringComparer.Ordinal)
            .ToDictionary(body => body.Method.CanonicalName, StringComparer.Ordinal);
        var declining = new HashSet<string>(StringComparer.Ordinal);
        var dropped = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);
        foreach (var body in bodies.Values)
        {
            var held = _facts.Held?.DirectVirtualCallers.Contains(body.Method.CanonicalName) == true;
            var instructions = body.Body.Instructions;
            for (var index = 0; index < instructions.Length; index++)
            {
                if (!RuntimeAsyncVirtualRequest.Is(instructions[index])) continue;
                // A validated body does not end with a call, so the request has an instruction after it.
                var targets = _targets.Find(program, body, instructions[index + 1])?.ToArray();
                // A call no lowered override can take keeps no request: its targets need not decline it.
                var undeclinable = targets is null || (!held && !targets.Any(target => target.Definition.IsRuntimeAsync));
                var needed = new List<string>();
                foreach (var target in undeclinable ? [] : targets!)
                {
                    if (target.Definition.IsRuntimeAsync) continue;
                    if (!_declinable.Prove(target) || !bodies.TryGetValue(target.CanonicalName, out var targetBody))
                    {
                        undeclinable = true;
                        break;
                    }
                    if (!Declines(targetBody.Body)) needed.Add(targetBody.Method.CanonicalName);
                }
                if (!undeclinable)
                {
                    _facts.Record(new DirectRequestKept(body.Method.CanonicalName));
                    declining.UnionWith(needed);
                    continue;
                }
                if (!dropped.TryGetValue(body.Method.CanonicalName, out var offsets))
                    dropped[body.Method.CanonicalName] = offsets = [];
                offsets.Add(index);
            }
        }
        return new DirectRequestPlan(bodies, declining, dropped);
    }

    // Whether the body declines before it calls anything. A pass that ran since the call was inserted may have put a nop or
    // a copy of an argument in front of it. Every reached body has an instruction after those (at least its ret or throw).
    private static bool Declines(CilMethodBody body) => RuntimeAsyncVirtualRequest.IsRuntimeAsyncCall(
        body.Instructions.First(static instruction => instruction.Operation is not
            (CilOperation.Nop or CilOperation.LoadArgument or CilOperation.LoadLocal or CilOperation.StoreLocal)),
        "DeclineDirect");
}
