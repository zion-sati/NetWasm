// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.ModuleEncoding;

/// <summary>
/// Decorator: keeps a function that holds a protected region (a try_table) out of its one caller where the caller would
/// otherwise hold none and calls it in an arm of an if, outside its loops. Wasmtime saves each callee-saved register a
/// function uses on any path in its prologue and restores it in each epilogue (it does not shrink-wrap), and a function
/// with a call in a try_table saves all of them: on aarch64 ten pairs, d8-d15 among them, stored and reloaded as a
/// serial chain. Inlined into a caller that holds no region, such a callee puts that frame on every path of the caller,
/// those that never reach it included: a dispatch over a virtual call's three targets, one of which takes a lock, saved
/// and restored every register on each call whichever target it took, and the channel benchmarks that took another ran
/// measurably longer, on Apple cores most, than with that target a call. A call outside the caller's loops runs at most
/// once for each call of the caller, so as a call the callee's frame never runs more often than inlined, and only when
/// the callee does; in a loop it may run many times for one call of the caller, where inlining pays it once, so such a
/// callee stays inlined. A call outside every if arm runs on each of the caller's paths (a branch around it aside), so
/// keeping it out would spare no path the frame and only add the call: it stays inlined too. The callees are those
/// Binaryen inlines by their one call (InliningGraph.SingleCaller). A callee that stays inlined, hinted, called in a
/// loop or called on every path, makes its caller hold its region, and the caller's other region callees then stay
/// inlined too, since its frame already saves everything.
/// </summary>
internal sealed class ProtectedRegionInliningWriter(
    IFunctionInlineAnnotationWriter inner,
    IInliningGraphReader graphs,
    IWasmProtectedRegionScanner regions) : IFunctionInlineAnnotationWriter
{
    private readonly IFunctionInlineAnnotationWriter _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IInliningGraphReader _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IWasmProtectedRegionScanner _regions = regions ?? throw new ArgumentNullException(nameof(regions));

    public void Write(IWasmBinaryWriter output, IReadOnlyList<WasmFunctionDefinition> functions, int functionImportCount)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentOutOfRangeException.ThrowIfNegative(functionImportCount);
        var kept = Keep(functions, functionImportCount);
        _inner.Write(output, kept.Count == 0
            ? functions
            : [.. functions.Select((function, index) => kept.Contains(index) ? function with { IsNoInlining = true } : function)],
            functionImportCount);
    }

    // The defined functions to mark never-inline, by their index among the definitions.
    internal HashSet<int> Keep(IReadOnlyList<WasmFunctionDefinition> functions, int functionImportCount)
    {
        var graph = _graphs.Read(functions, functionImportCount);
        // Each body's regions and calls, read on all cores.
        var scanned = OrderedParallel.Map(functions.Count, function => _regions.Scan(functions[function].Body));
        // Whether each function holds a region once the callees Binaryen inlines into it are in it, callees first.
        var holds = new bool[functions.Count];
        var kept = new HashSet<int>();
        foreach (var node in graph.CalleesFirst)
        {
            var facts = scanned[node.Function];
            // A callee that stays inlined whatever this rule says: hinted, called in one of the caller's loops, or called
            // outside every arm of its ifs.
            bool Stays(int callee)
            {
                var index = (uint)(callee + functionImportCount);
                return !graph.SingleCaller[callee] || facts.CalledInLoops.Contains(index)
                    || !facts.CalledInArms.Contains(index);
            }
            var holding = node.Inlined.Where(callee => holds[callee]).ToList();
            var held = facts.HoldsTryTable || holding.Any(Stays);
            if (!held) kept.UnionWith(holding);
            holds[node.Function] = held;
        }
        return kept;
    }
}
