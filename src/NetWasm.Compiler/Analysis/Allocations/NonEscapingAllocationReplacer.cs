// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations;

// An object a method allocates and reaches only through its locals, to read
// and write its fields and test it for null, needs no allocation: each field
// becomes a local, as .NET's JIT promotes the fields of an object it allocates
// on the stack. foreach over an array seen as IEnumerable<T> allocates such an
// enumerator once its calls are direct and inlined.
//
// The constructor must only set fields (IConstructorFieldStoreReader), and every
// load of the object must see the newest one of its type (IObjectFreshnessProver),
// so the field locals always hold the fields of the object a load would give.
// Where that fails for all objects of a type, as with the two enumerators Zip
// reads by turns, those no local shares are taken each for itself.
internal sealed class NonEscapingAllocationReplacer(
    INonFallthroughEntryFinder entries,
    IReplaceableAllocationFinder allocations,
    IObjectReplacementMethodReader methods,
    IReplaceableObjectPlanner planner,
    IAllocationGrouper groups,
    IObjectReplacementWriter writer,
    bool enabled) : INonEscapingAllocationReplacer
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IReplaceableAllocationFinder _allocations = allocations ?? throw new ArgumentNullException(nameof(allocations));
    private readonly IObjectReplacementMethodReader _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IReplaceableObjectPlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));
    private readonly IAllocationGrouper _groups = groups ?? throw new ArgumentNullException(nameof(groups));
    private readonly IObjectReplacementWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled || !body.Instructions.Any(static instruction => instruction.Operation == CilOperation.NewObject))
        {
            return body;
        }
        var entries = _entries.Find(body);
        var allocations = _allocations.Find(body, entries);
        if (allocations.Count == 0)
        {
            return body;
        }
        var method = _methods.Read(body, entries);
        var objects = allocations
            .GroupBy(static allocation => allocation.Type)
            .SelectMany(ofOneType => Plan(method, [.. ofOneType]))
            .ToImmutableArray();
        return objects.IsEmpty ? body : _writer.Write(body, objects);
    }

    private IEnumerable<ReplaceableObject> Plan(ObjectReplacementMethod method, ImmutableArray<ReplaceableAllocation> ofOneType)
    {
        if (_planner.Plan(method, ofOneType) is { } together) return [together];
        return ofOneType.Length > 1 && _groups.Group(method, ofOneType) is { Count: > 1 } groups
            ? groups.Select(group => _planner.Plan(method, group)).OfType<ReplaceableObject>()
            : [];
    }
}
