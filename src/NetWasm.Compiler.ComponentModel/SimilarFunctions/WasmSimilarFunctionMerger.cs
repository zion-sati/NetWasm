// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

/// <summary>
/// Merges functions that do the same but for the constants they use and the functions they call, such as a generic
/// method's code for each of its types. One shared body is added after the module's functions, and each copy keeps its
/// index and calls it, so an export, a table entry or a function's index held as a value still names the same function.
/// </summary>
/// <remarks>
/// The shared body calls a copy's own callees through a function table of its own. Entries in the module's table would do
/// as well, but native code that calls a wrong function pointer must trap as it did, not reach one of them.
/// </remarks>
public sealed class WasmSimilarFunctionMerger(
    IWasmSimilarFunctionFinder finder,
    IWasmFunctionTypeReader functionTypes,
    IWasmSharedFunctionPlanner planner,
    IWasmReferenceTypesReader referenceTypes,
    IWasmSharedFunctionProfitability profitability,
    IWasmSharedFunctionSlotPlanner slots,
    IWasmSharedFunctionTypePlanner types,
    IWasmSharedBodyWriter sharedBodies,
    IWasmForwardingBodyWriter forwardingBodies,
    IWasmFunctionAdditionWriter writer) : IWasmSimilarFunctionMerger
{
    private readonly IWasmSimilarFunctionFinder _finder = finder ?? throw new ArgumentNullException(nameof(finder));
    private readonly IWasmFunctionTypeReader _functionTypes = functionTypes ?? throw new ArgumentNullException(nameof(functionTypes));
    private readonly IWasmSharedFunctionPlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));
    private readonly IWasmReferenceTypesReader _referenceTypes = referenceTypes ?? throw new ArgumentNullException(nameof(referenceTypes));
    private readonly IWasmSharedFunctionProfitability _profitability = profitability ?? throw new ArgumentNullException(nameof(profitability));
    private readonly IWasmSharedFunctionSlotPlanner _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly IWasmSharedFunctionTypePlanner _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IWasmSharedBodyWriter _sharedBodies = sharedBodies ?? throw new ArgumentNullException(nameof(sharedBodies));
    private readonly IWasmForwardingBodyWriter _forwardingBodies = forwardingBodies ?? throw new ArgumentNullException(nameof(forwardingBodies));
    private readonly IWasmFunctionAdditionWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));

    public WasmSimilarFunctionMergeResult Merge(byte[] coreModule)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        var module = _functionTypes.Read(coreModule);
        // Every engine takes a module's first table; one more must not make the module need a newer engine.
        var mayCallThroughTable = module.TableCount == 0 || _referenceTypes.Needs(coreModule);
        WasmSharedFunction[] shared =
        [
            .. _finder.Find(coreModule, module.OfFunctions)
                .Select(functions => _planner.Plan(functions, module.ParameterCounts[(int)functions.Type]))
                .Where(function => (mayCallThroughTable || function.Callees.Count == 0) &&
                    _profitability.Pays(function, (uint)module.OfFunctions.Count)),
        ];
        if (shared.Length == 0) return new(coreModule, 0);
        var table = _slots.Plan(shared);
        var added = _types.Plan(coreModule, shared);
        var functions = new List<WasmAddedFunction>();
        var bodies = new byte[]?[module.OfFunctions.Count - module.ImportedFunctionCount];
        for (var index = 0; index < shared.Length; index++)
        {
            var function = shared[index];
            var sharedFunction = (uint)(module.OfFunctions.Count + index);
            functions.Add(new(added.Indices[index],
                _sharedBodies.Write(coreModule, function, module.OfFunctions, module.TableCount)));
            for (var copy = 0; copy < function.Copied.Copies.Count; copy++)
            {
                uint? slot = function.Callees.Count > 0 ? table.FirstSlots[index][copy] : null;
                var copied = function.Copied.Copies[copy];
                bodies[copied.Function] = _forwardingBodies.Write(coreModule, function, copied, slot, sharedFunction);
            }
        }
        return new(_writer.Write(coreModule, new(added.Added, functions, bodies, table.Functions)),
            shared.Sum(static function => function.Copied.Copies.Count));
    }
}
