// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;

namespace NetWasm.Runtime.Pack.Materialization;

internal sealed class RuntimeMemoryPlanBuilder : IRuntimeMemoryPlanBuilder
{
    // A coarser base only keeps a linked runtime while the application's data grows; past a few
    // pages it would spend memory for nothing.
    internal const long MaximumGlobalBaseAlignmentBytes = 16 * 1024 * 1024;

    // A wasm32 memory stops one page short of 4 GiB, which the application module's memory import declares: the
    // compiler proves an address up to 64 KiB above one an access reached non-null, which holds while the memory ends
    // 64 KiB or more below 2^32 (and a size of 4 GiB does not fit a 32-bit size_t).
    internal const long Wasm32MaximumMemorySizeBytes = 4_294_967_296 - 65_536;

    public RuntimeMemoryPlan Build(RuntimeMemoryLayoutRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Target);
        var target = request.Target;
        var pointerSize = target.Target switch
        {
            "wasm32" => 4,
            "wasm64" => 8,
            _ => throw new InvalidOperationException("The NetWasm runtime target is unsupported."),
        };
        // The native stack is below the application's data, which the compiler starts at its size.
        if (request.WasmPageSize != 65_536 ||
            target.PointerSizeBytes != pointerSize || target.Alignment <= 0 ||
            (target.Alignment & (target.Alignment - 1)) != 0 || target.NativeStackSizeBytes < 0 ||
            target.NativeStackSizeBytes % target.Alignment != 0 ||
            request.ApplicationStaticDataEnd < target.NativeStackSizeBytes)
            throw new InvalidOperationException("The NetWasm application memory layout is invalid.");

        var initialHeap = request.InitialHeapSizeBytes ?? target.DefaultInitialHeapSizeBytes;
        var maximum = request.MaximumMemorySizeBytes ?? target.DefaultMaximumMemorySizeBytes;
        if (initialHeap < 0 || maximum <= 0 || maximum > target.MaximumMemorySizeBytes ||
            maximum % request.WasmPageSize != 0 ||
            (pointerSize == 4 && maximum > Wasm32MaximumMemorySizeBytes))
            throw new InvalidTaskInputException("The requested NetWasm memory limits are invalid.");

        var baseAlignment = Math.Max(target.Alignment, request.GlobalBaseAlignmentBytes);
        if (request.GlobalBaseAlignmentBytes < 0 || request.GlobalBaseAlignmentBytes > MaximumGlobalBaseAlignmentBytes ||
            (baseAlignment & (baseAlignment - 1)) != 0)
            throw new InvalidTaskInputException(
                "NetWasmRuntimeGlobalBaseAlignment must be a power of two of at most 16 MiB.");

        try
        {
            var globalBase = checked((request.ApplicationStaticDataEnd + baseAlignment - 1) /
                baseAlignment * baseAlignment);
            // The alignment only spares a relink: where it does not fit the maximum memory, the
            // runtime starts where it would without it, so no build fails for asking.
            if (globalBase > maximum && baseAlignment > target.Alignment)
                return Build(request with { GlobalBaseAlignmentBytes = 0 });
            if (globalBase > maximum)
                throw new InvalidTaskInputException("The requested NetWasm maximum memory is smaller than the application layout.");
            return new(target.Target, pointerSize, request.WasmPageSize, target.Alignment,
                request.ApplicationStaticDataEnd, globalBase, initialHeap, maximum, target.NativeStackSizeBytes);
        }
        catch (OverflowException exception)
        {
            throw new InvalidTaskInputException("The requested NetWasm memory layout is too large.", exception);
        }
    }
}
