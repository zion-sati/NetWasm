// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

// A callee's effects as they are known apply to the origins of the arguments it is given; a call whose bodies or their
// effects are not known may write and keep them all.
internal sealed class ManagedCallEffectApplier(
    IManagedCallReader calls,
    IManagedCallTargetFinder targets,
    IRuntimeIntrinsicRegistry intrinsics) : IManagedCallEffectApplier
{
    private readonly IManagedCallReader _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IManagedCallTargetFinder _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public ImmutableHashSet<int> Apply(
        ByRefBodyRequest request,
        CilInstruction instruction,
        IReadOnlyList<ImmutableHashSet<int>> stack,
        ByRefEffectMarks marks)
    {
        var call = _calls.Read(instruction, stack);
        if (_intrinsics.TryGetIntrinsic(call.Definition.Key, out var intrinsic) &&
            IsAliasPreservingIntrinsic(intrinsic))
        {
            return call.Arguments.Values
                .Aggregate(ImmutableHashSet<int>.Empty,
                    (current, origins) => current.Union(origins));
        }

        var targets = _targets.Find(request, instruction, call);
        if (targets is null || targets.Count == 0)
        {
            marks.MarkUnknown(call.Arguments.Values);
            return [];
        }

        var result = ImmutableHashSet<int>.Empty;
        foreach (var target in targets)
        {
            if (!request.Effects.TryGetValue(target, out var targetEffects))
            {
                marks.MarkUnknown(call.Arguments.Values);
                return [];
            }
            marks.Callees.Add(target);
            foreach (var argument in targetEffects.WrittenArguments)
            {
                if (call.Arguments.TryGetValue(argument, out var origins))
                {
                    marks.Write(origins);
                }
            }
            foreach (var argument in targetEffects.EscapedArguments)
            {
                if (call.Arguments.TryGetValue(argument, out var origins))
                {
                    marks.Escape(origins);
                }
            }
            foreach (var argument in targetEffects.ReturnedArgumentAliases)
            {
                if (call.Arguments.TryGetValue(argument, out var origins))
                {
                    result = result.Union(origins);
                }
            }
        }
        return result;
    }

    private static bool IsAliasPreservingIntrinsic(RuntimeIntrinsic intrinsic) =>
        intrinsic is RuntimeIntrinsic.UnsafeAdd or
            RuntimeIntrinsic.UnsafeAs or
            RuntimeIntrinsic.UnsafeAsRef or
            RuntimeIntrinsic.UnsafeAsRefManaged or
            RuntimeIntrinsic.UnsafeAddByteOffset or
            RuntimeIntrinsic.NonZeroAddress;
}
