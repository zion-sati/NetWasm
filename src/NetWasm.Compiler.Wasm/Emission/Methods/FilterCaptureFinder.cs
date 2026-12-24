// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// A filter captures each local and argument its body names, and each a safepoint inside its body reads as a root. The
// filter funclet reads them from the filter environment, which the method fills from their frame slots, so they need
// frame storage.
internal sealed class FilterCaptureFinder(IExceptionGroupEnumerator exceptionGroups, IFilterBodyReader bodies) : IFilterCaptureFinder
{
    private readonly IExceptionGroupEnumerator _exceptionGroups = exceptionGroups ??
        throw new ArgumentNullException(nameof(exceptionGroups));
    private readonly IFilterBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));

    public ImmutableHashSet<CapturedSlot>? Find(StructuredMethod method, MethodRootMap roots)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(roots);
        var slots = ImmutableHashSet.CreateBuilder<CapturedSlot>();
        var hasFilters = false;
        foreach (var clause in _exceptionGroups.Enumerate(method).SelectMany(group => method.ExceptionGroups[group].Clauses))
        {
            if (clause.Kind != CilExceptionRegionKind.Filter || clause.FilterBlock is null) continue;
            hasFilters = true;
            foreach (var instruction in _bodies.Read(method, clause.FilterBody))
            {
                if (Named(instruction) is { } named) slots.Add(named);
                if (!roots.Safepoints.TryGetValue(instruction.Offset, out var safepoint)) continue;
                foreach (var source in safepoint.Roots.Concat(safepoint.ConstructorCallRoots))
                {
                    if (Rooted(source) is { } rooted) slots.Add(rooted);
                }
            }
        }
        return hasFilters ? slots.ToImmutable() : null;
    }

    private static CapturedSlot? Named(CilInstruction instruction) => instruction.Operation switch
    {
        CilOperation.LoadArgument or CilOperation.StoreArgument or CilOperation.LoadArgumentAddress =>
            new(true, CilOperandReader.GetIndex(instruction)),
        CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress =>
            new(false, CilOperandReader.GetIndex(instruction)),
        _ => null,
    };

    private static CapturedSlot? Rooted(RootSource source) => source.Kind switch
    {
        RootSourceKind.Argument or RootSourceKind.ManagedAddressArgument => new(true, source.Index),
        RootSourceKind.Local or RootSourceKind.ManagedAddressLocal => new(false, source.Index),
        _ => null,
    };
}
