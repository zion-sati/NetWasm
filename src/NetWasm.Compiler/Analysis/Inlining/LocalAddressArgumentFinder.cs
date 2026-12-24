// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

// The positions, among the callee's parameters, of a call's arguments that are the address of one of the caller's
// locals or arguments, pushed in the call's block or before a join the call alone takes it past: what the priority
// tier weighs a by-reference callee past its budget by, both where the inliner meets the call and where the resolver
// judges a wrapper whose own body makes it (see ManagedInliningResolver.ByReferenceBodyILBytes).
internal sealed class LocalAddressArgumentFinder : ILocalAddressArgumentFinder
{
    public ImmutableHashSet<int> Find(
        StackSlotProducers producers, int call, MethodInstanceModel method, IJoinedLocalAddresses joined)
    {
        ArgumentNullException.ThrowIfNull(producers);
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(joined);
        var instructions = producers.Body.Instructions;
        var constructs = instructions[call].Operation == CilOperation.NewObject;
        if (!producers.Stacks.TryGetValue(instructions[call].Offset, out var stack))
        {
            return [];
        }
        var arguments = method.Signature.ArgumentCount(!method.Definition.IsStatic && !constructs);
        // The callee's parameters count its instance, which newobj does not take from the stack.
        var first = stack.Length - arguments - (constructs ? 1 : 0);
        var found = Enumerable.Range(Math.Max(0, stack.Length - arguments), Math.Min(arguments, stack.Length)).Where(depth =>
                (producers.Find(call, depth) ?? joined.Producer(call, depth)) is { } producer &&
                instructions[producer].Operation is CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress)
            .Select(depth => depth - first)
            .ToImmutableHashSet();
        // A value type's newobj constructs its instance in a temporary of the caller, whose address the
        // constructor receives.
        return constructs && method.DeclaringType.IsValueType ? found.Add(0) : found;
    }
}
