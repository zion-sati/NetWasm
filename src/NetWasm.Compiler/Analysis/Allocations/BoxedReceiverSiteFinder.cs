// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Allocations;

internal sealed class BoxedReceiverSiteFinder(
    ICalledMethodResolver calledMethods,
    IReceiverReferenceClassifier references,
    INullableTypeResolver nullableTypes,
    ITypeRelationshipClassifier relationships,
    IStackEffectResolver effects,
    INonFallthroughEntryFinder entries) : IBoxedReceiverSiteFinder
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IReceiverReferenceClassifier _references = references ?? throw new ArgumentNullException(nameof(references));
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));
    private readonly ITypeRelationshipClassifier _relationships = relationships ?? throw new ArgumentNullException(nameof(relationships));
    private readonly IStackEffectResolver _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public IReadOnlyList<BoxedReceiverSite> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var entries = _entries.Find(body);
        var sites = new List<BoxedReceiverSite>();
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            if (body.Instructions[index] is { Operation: CilOperation.Box, Operand: CilOperand.TypeIdentity { Value: var type } } &&
                type.IsValueType && !type.ContainsGenericParameters && _nullableTypes.Resolve(type) is null &&
                FindReceiverCall(body.Instructions, entries, index, type) is { } site)
            {
                sites.Add(site);
            }
        }
        return sites;
    }

    // The call that takes the box as its receiver, when nothing else in the
    // box's block reads it.
    private BoxedReceiverSite? FindReceiverCall(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entries, int box, CliTypeIdentity type)
    {
        int? cast = null;
        // Values pushed above the box. A body ends in a branch, return or throw,
        // whose stack effects are not followed, so the walk stops within it.
        var above = 0;
        for (var index = box + 1; ; index++)
        {
            var instruction = instructions[index];
            if (entries.Contains(instruction.Offset))
            {
                return null;
            }
            if (above == 0 && cast is null && instruction is { Operation: CilOperation.CastClass, Operand: CilOperand.TypeIdentity { Value: var target } } &&
                !target.ContainsGenericParameters &&
                _relationships.Classify(type, _nullableTypes.Resolve(target) ?? target).IsAssignmentCompatible)
            {
                // The cast cannot fail.
                cast = index;
                continue;
            }
            if (_effects.Resolve(instruction) is not var (pops, pushes) || pops > above + 1)
            {
                return null;
            }
            if (pops == above + 1)
            {
                return instruction.Operation == CilOperation.CallVirtual &&
                    instructions[index - 1].Operation != CilOperation.Constrained && DispatchesOnTheBox(instruction)
                    ? new BoxedReceiverSite(box, cast, index, type)
                    : null;
            }
            above += pushes - pops;
        }
    }

    // Only a virtual method, which is an instance method, dispatches on the box. One that hands out a reference into its
    // receiver needs the box: a local is gone when the method returns, and the next round of a loop stores into it again.
    private bool DispatchesOnTheBox(CilInstruction call) =>
        _calledMethods.Resolve(call) is { Definition.IsVirtual: true } method && !_references.HandsOut(method);
}
