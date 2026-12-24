// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;

internal sealed class ByRefAggregateParameterFinder(
    IArgumentSignatureTypeResolver argumentTypes,
    IValueLayoutProvider values,
    IPromotableAggregateDecider promotable) : IByRefAggregateParameterFinder
{
    private readonly IArgumentSignatureTypeResolver _argumentTypes = argumentTypes ?? throw new ArgumentNullException(nameof(argumentTypes));
    private readonly IValueLayoutProvider _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly IPromotableAggregateDecider _promotable = promotable ?? throw new ArgumentNullException(nameof(promotable));

    public Dictionary<int, ManagedByRefAggregateParameterPlan> Find(StructuredMethodHeader header)
    {
        var signature = header.MethodInstance?.Signature ?? header.Method.Signature;
        var parameterCount = signature.ArgumentCount(!header.Method.IsStatic);
        var candidates = new Dictionary<int, ManagedByRefAggregateParameterPlan>();
        for (var index = 0; index < parameterCount; index++)
        {
            var parameter = _argumentTypes.Resolve(header, index);
            if (parameter.StackKind != CliValueKind.ManagedAddress ||
                parameter.ElementType is not { StackKind: CliValueKind.ValueType } aggregate)
            {
                continue;
            }

            // The address comes from the caller, so the lanes are read where it points: it must be word aligned.
            var layout = _values.GetValueLayout(aggregate);
            if (!_promotable.Decide(layout) || layout.Alignment % sizeof(int) != 0)
            {
                continue;
            }

            candidates.Add(
                index,
                new(aggregate, layout.Size, AddressTakenAggregateLocalPlan.CreateI4Storage(aggregate, layout.Size).StorageSlots));
        }
        return candidates;
    }
}
