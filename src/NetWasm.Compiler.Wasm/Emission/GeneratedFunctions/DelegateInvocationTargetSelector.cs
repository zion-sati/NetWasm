// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

// An invoke's bindings, ordered by target. Every invoke of a compile asks about the same bindings, so they are grouped by
// invoke once and each selection is a lookup: scanning every binding for each invoke cost the issue-253 three-app 80 s
// on one thread. The grouping kept is that of the bindings last asked about; a selection for other bindings groups
// those, and a race between threads only groups the same bindings twice.
internal sealed class DelegateInvocationTargetSelector :
    IDelegateInvocationTargetSelector
{
    private BindingsByInvoke? _grouped;

    public ImmutableArray<ManagedDelegateBinding> Select(
        MethodInstanceModel invoke,
        ImmutableArray<ManagedDelegateBinding> bindings)
    {
        ArgumentNullException.ThrowIfNull(invoke);
        bindings = bindings.IsDefault ? [] : bindings;
        var grouped = Volatile.Read(ref _grouped);
        if (grouped is null || grouped.Bindings != bindings)
        {
            grouped = new BindingsByInvoke(bindings);
            Volatile.Write(ref _grouped, grouped);
        }
        return grouped.Of(invoke.CanonicalName);
    }

    private sealed class BindingsByInvoke(ImmutableArray<ManagedDelegateBinding> bindings)
    {
        private readonly Dictionary<string, ImmutableArray<ManagedDelegateBinding>> _byInvoke = bindings
            .GroupBy(static binding => binding.InvokeIdentity.CanonicalName, StringComparer.Ordinal)
            .ToDictionary(
                static group => group.Key,
                static group => group
                    .OrderBy(static binding => binding.TargetIdentity.CanonicalName, StringComparer.Ordinal)
                    .ToImmutableArray(),
                StringComparer.Ordinal);

        // The array grouped (an ImmutableArray compares by the array it wraps).
        public ImmutableArray<ManagedDelegateBinding> Bindings { get; } = bindings;

        internal ImmutableArray<ManagedDelegateBinding> Of(string invoke) =>
            _byInvoke.TryGetValue(invoke, out var selected) ? selected : [];
    }
}
