// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.DeadValues;

internal interface IEffectFreeBodyReader
{
    // The methods (by canonical name) a call of this one runs, which must do nothing a later instruction could see for
    // it to do nothing either; or null when it may do something whatever they do.
    ImmutableHashSet<string>? Read(ManagedMethodBody method);
}

// A method does nothing a caller could tell, beyond the value it returns, when its body is what runs (RunningBodyClassifier),
// a call of it runs no class constructor (MethodInitializationTriggerClassifier: a type initialized at a precise point
// runs its constructor before the method), it takes no lock (synchronized), it has no protected regions, every loop of
// it finishes (FiniteBodyProver), and every instruction it can reach either returns, has no effect
// (InstructionEffectClassifier: a static field read is one, as it may run a class constructor), or is a direct call,
// which needs its callee to do nothing in turn. A virtual or indirect call, or one that suspends, is an effect.
// A call keeps what it passes alive up to the call on desktop .NET, and the collector must not end a lifetime earlier
// than desktop does, so a method counts only when it is static and takes nothing a collector traces (primitive values
// and vectors only). A [MethodImpl(NoInlining)] method is no different, as LLVM's dead code elimination treats it.
//
// Cost: one walk of the reachable instructions, then the loop proof for a body that has loops and got that far.
internal sealed class EffectFreeBodyReader(
    IInstructionEffectClassifier effects,
    IRunningBodyClassifier running,
    IMethodInitializationTriggerClassifier initialization,
    IFiniteBodyProver loops,
    IDirectCallReader directCalls) : IEffectFreeBodyReader
{
    private readonly IInstructionEffectClassifier _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly IRunningBodyClassifier _running = running ?? throw new ArgumentNullException(nameof(running));
    private readonly IMethodInitializationTriggerClassifier _initialization =
        initialization ?? throw new ArgumentNullException(nameof(initialization));
    private readonly IFiniteBodyProver _loops = loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly IDirectCallReader _directCalls = directCalls ?? throw new ArgumentNullException(nameof(directCalls));

    public ImmutableHashSet<string>? Read(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var definition = method.Method.Definition;
        if (!_running.Runs(definition) || definition.IsSynchronized || _initialization.Classify(definition) ||
            !(definition.IsStatic && Untraced(method.Method.Signature.ParameterTypes)))
        {
            return null;
        }
        var graph = method.ControlFlow.Graph;
        var body = graph.MethodBody;
        if (!body.ExceptionRegions.IsEmpty) return null;
        var entryStacks = method.ControlFlow.InstructionEntryStacks;
        var needs = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        foreach (var block in graph.Blocks)
        {
            if (!graph.ReachableBlocks.Contains(block.Index)) continue;
            var start = CilInstructionIndex.Of(body.Instructions, block.Instructions[0]);
            for (var index = start; index < start + block.Instructions.Length; index++)
            {
                var instruction = body.Instructions[index];
                if (instruction.Operation == CilOperation.Return ||
                    _effects.Classify(body.Instructions, entryStacks, index, start) == InstructionEffect.None)
                {
                    continue;
                }
                if (_directCalls.Read(instruction) is not { } callee) return null;
                needs.Add(callee.CanonicalName);
            }
        }
        return _loops.Finishes(method.ControlFlow) ? needs.ToImmutable() : null;
    }

    private static bool Untraced(IEnumerable<CliValueKind> parameters)
    {
        foreach (var parameter in parameters)
        {
            if (parameter is not (CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or CliValueKind.F8 or
                CliValueKind.NativeInt or CliValueKind.V128))
            {
                return false;
            }
        }
        return true;
    }
}
