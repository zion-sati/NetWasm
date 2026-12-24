// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Tests.Aggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;

namespace NetWasm.Compiler.Wasm.Tests.ByRefAggregates;

// The scan of one candidate parameter, index 0, and the stacks its origins form.
internal static class ByRefFixture
{
    internal static ByRefOriginScan Scan() => new(new()
    {
        [0] = new(AggregateFixture.Aggregate, 8, AddressTakenAggregateLocalPlan.CreateI4Storage(AggregateFixture.Aggregate, 8).StorageSlots),
    });

    internal static ByRefOrigin Parameter(int index = 0) => new(index, null);

    internal static ByRefOrigin Lane(int index = 0, CliValueKind kind = CliValueKind.I4) =>
        new(index, new(index, 4, 4, kind, false));

    internal static List<ImmutableHashSet<ByRefOrigin>> Stack(params ByRefOrigin[][] sets) =>
        [.. sets.Select(set => set.ToImmutableHashSet())];

    internal static string Show(IEnumerable<ImmutableHashSet<ByRefOrigin>> stack) => string.Join(",", stack.Select(set =>
        "{" + string.Join(" ", set.Select(origin => $"{origin.ParameterIndex}{(origin.Projection is null ? "" : "*")}").Order()) + "}"));
}
