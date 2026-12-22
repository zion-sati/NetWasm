// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;

internal sealed class AggregateLocalFinder(
    IValueLayoutProvider values,
    IPromotableAggregateDecider promotable) : IAggregateLocalFinder
{
    private readonly IValueLayoutProvider _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly IPromotableAggregateDecider _promotable = promotable ?? throw new ArgumentNullException(nameof(promotable));

    public Dictionary<int, AddressTakenAggregateLocalPlan> Find(StructuredMethod method)
    {
        var locals = method.Header.LocalSignatureTypes;
        return method.Header.Instructions
            .Where(instruction =>
                method.InstructionEntryStacks.ContainsKey(instruction.Offset) &&
                instruction.Operation == CilOperation.LoadLocalAddress)
            .Select(CilOperandReader.GetIndex)
            .Distinct()
            .Where(index => (uint)index < (uint)locals.Length && locals[index].StackKind == CliValueKind.ValueType)
            .Select(index => (Index: index, Type: locals[index], Layout: _values.GetValueLayout(locals[index])))
            .Where(local => _promotable.Decide(local.Layout))
            .ToDictionary(
                local => local.Index,
                local => AddressTakenAggregateLocalPlan.CreateI4Storage(local.Type, local.Layout.Size));
    }
}
