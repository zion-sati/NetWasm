// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// Puts the stackalloc blocks of a constant size at the end of the frame that the inner planner makes.
internal sealed class FixedStackBlockPlanner(IValueFrameLayoutPlanner inner, IFixedStackBlockFinder blocks) : IValueFrameLayoutPlanner
{
    private readonly IValueFrameLayoutPlanner _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IFixedStackBlockFinder _blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));

    public ValueFrameLayout Create(StructuredMethod method, NativeImportLookups? nativeImports = null,
        MemberExecutionReads? memberExecution = null,
        ManagedByRefMethodEffects? byRefEffects = null,
        AddressTakenScalarPromotionPlan? addressTakenScalarPromotions = null,
        AddressTakenAggregatePromotionPlan? addressTakenAggregatePromotions = null,
        ScalarCallLifetimePlan? scalarCallLifetimes = null,
        ReturnBufferLocal? returnBufferLocal = null,
        StructConventionStorage? structConventions = null)
    {
        ArgumentNullException.ThrowIfNull(method);
        var sizes = _blocks.Find(method);
        var layout = _inner.Create(sizes.IsEmpty ? method : WithoutBlocks(method, sizes), nativeImports, memberExecution, byRefEffects,
            addressTakenScalarPromotions, addressTakenAggregatePromotions, scalarCallLifetimes, returnBufferLocal, structConventions);
        if (sizes.IsEmpty) return layout;
        var offsets = ImmutableDictionary.CreateBuilder<int, FixedStackBlock>();
        var end = layout.Size;
        foreach (var (instruction, size) in sizes)
        {
            end = BarebonesMemory.FrameSize(end);
            offsets.Add(instruction, new(end, size));
            end = checked(end + size);
        }
        return layout with { Size = BarebonesMemory.FrameSize(end), FixedStackBlocks = offsets.ToImmutable() };
    }

    // What is left of such a stackalloc for the rest of the frame is its size's conversion to a native integer.
    private static StructuredMethod WithoutBlocks(StructuredMethod method, ImmutableSortedDictionary<int, int> sizes) => method with
    {
        Header = method.Header with
        {
            Instructions = [.. method.Header.Instructions.Select(instruction => sizes.ContainsKey(instruction.Offset)
                ? instruction with { Operation = CilOperation.ConvertNativeUInt }
                : instruction)],
        },
    };
}
