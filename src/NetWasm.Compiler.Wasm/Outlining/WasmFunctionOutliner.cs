// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading.Tasks;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Outlining;

/// <summary>
/// Moves code a function rarely runs into functions of its own, so that the engine keeps no registers or frame room
/// for it on the function's other paths. A selector (Strategy) names each body's regions; each region is planned
/// (IWasmOutlineRegionAnalyzer) and written (IWasmOutlinedBodyWriter, IWasmOutlineFunctionWriter), and the region's function is appended past every other
/// function, so no index moves. A region's function is never inlined and compiles no method of its own: it runs in the
/// activation of the method whose body it came from. A region that cannot move as it is fails the compile, naming its
/// function.
/// </summary>
internal sealed class WasmFunctionOutliner(ITargetLayout layouts, IWasmOutlineRegionAnalyzer regions,
    IWasmOutlinedBodyWriter bodies, IWasmOutlineFunctionWriter regionFunctions) : IWasmFunctionOutliner
{
    private readonly IWasmOutlineRegionAnalyzer _regions = regions ?? throw new ArgumentNullException(nameof(regions));
    private readonly IWasmOutlinedBodyWriter _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IWasmOutlineFunctionWriter _regionFunctions = regionFunctions ??
        throw new ArgumentNullException(nameof(regionFunctions));
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    public void Outline(List<WasmFunctionDefinition> functions, int importedFunctionCount, IWasmOutlineRegionSelector selector)
    {
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentOutOfRangeException.ThrowIfNegative(importedFunctionCount);
        ArgumentNullException.ThrowIfNull(selector);
        var count = functions.Count;
        var target = _layouts.Target;
        var bodies = new WasmBody?[count];
        var plans = new ImmutableArray<WasmOutlinePlan>[count];
        var failures = new Exception?[count];
        Parallel.For(0, count, function =>
        {
            try
            {
                var body = new WasmBody(functions[function], target);
                var regions = selector.Select(body);
                if (regions.IsEmpty) return;
                bodies[function] = body;
                plans[function] = _regions.Analyze(body, regions, callee =>
                {
                    var defined = (long)callee - importedFunctionCount;
                    return defined >= 0 && defined < count && functions[(int)defined].Type is
                    { Parameters.IsEmpty: true, Result: CliValueKind.Void };
                });
            }
            catch (Exception failure) when (failure is InvalidDataException or InvalidOperationException)
            {
                failures[function] = failure;
            }
        });
        // The first function's failure, whichever thread met it first.
        for (var function = 0; function < count; function++)
        {
            if (failures[function] is { } failure)
            {
                throw new InvalidOperationException(
                    $"Function {functions[function].Name} cannot be outlined: {failure.Message}", failure);
            }
        }

        // Each region's function, by its index, in the order of the functions and regions they come from.
        var indices = new int[count][];
        var next = importedFunctionCount + count;
        for (var function = 0; function < count; function++)
        {
            if (bodies[function] is null) continue;
            indices[function] = new int[plans[function].Length];
            for (var plan = 0; plan < plans[function].Length; plan++)
            {
                if (plans[function][plan].Region.Kind == WasmOutlineRegionKind.Tail) indices[function][plan] = next++;
            }
        }
        var outlined = new List<WasmFunctionDefinition>?[count];
        var bodiesOut = new WasmOutlinedBody[count];
        Parallel.For(0, count, function =>
        {
            if (bodies[function] is not { } body) return;
            var definition = functions[function];
            bodiesOut[function] = _bodies.Write(body, plans[function], indices[function]);
            var made = new List<WasmFunctionDefinition>();
            foreach (var plan in plans[function])
            {
                if (plan.Region.Kind != WasmOutlineRegionKind.Tail) continue;
                made.Add(_regionFunctions.Write(body, definition.Type, plan, $"{definition.Name}.outlined.{made.Count}"));
            }
            outlined[function] = made;
        });
        for (var function = 0; function < count; function++)
        {
            if (bodies[function] is null) continue;
            functions[function] = functions[function] with
            {
                Body = bodiesOut[function].Body,
                CallSites = bodiesOut[function].CallSites,
            };
            functions.AddRange(outlined[function]!);
        }
    }
}
