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
/// Decorator: keeps a function with loops out of its one caller where the caller's other code has loops too and the
/// caller, with every function Binaryen inlines into it, would exceed CombinedInstructionLimit instructions. Binaryen
/// inlines a function with one call up to its one-caller size limit, which measures the callee alone, so a routine of
/// loop nests joins a caller of loop nests however large the two become, and Wasmtime's code for the joined function
/// can run more instructions than for the two apart, as MatInv4's matrix inversion did: 14% more once Binaryen inlined
/// its second minor routine (2,933 instructions, 14 loops) into the benchmark's loops (2,002 instructions, 14 loops).
/// The largest such callees are marked never-inline, callees first, until the caller fits; they stay calls. Sizes are
/// the instructions Binaryen counts (IWasmInstructionCounter) of a function with everything inlined into it, a hinted
/// callee once for each call. The loops of a callee called only on the way to a throw (IWasmThrowPathCallScanner) are
/// not its caller's: they run as the caller fails, as a name read for an exception's message does, not in its loops,
/// so they neither make a caller one of loops nor make the callee one to keep out. A function hinted to inline keeps
/// its hint, and a callee whose loops would be the caller's only ones stays inlined. A callee with one caller counts
/// toward that caller even where Binaryen will not inline it, past its one-caller limit as it measures the callee.
/// </summary>
internal sealed class LoopNestInliningLimitWriter(
    IFunctionInlineAnnotationWriter inner,
    IInliningGraphReader graphs,
    IWasmInstructionCounter instructions,
    IWasmLoopCounter loops,
    IWasmThrowPathCallScanner throwPaths) : IFunctionInlineAnnotationWriter
{
    // The most instructions a caller with loops may reach by inlining a single-caller function with loops.
    internal const long CombinedInstructionLimit = 3000;

    private readonly IFunctionInlineAnnotationWriter _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IInliningGraphReader _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IWasmInstructionCounter _instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));
    private readonly IWasmLoopCounter _loops = loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly IWasmThrowPathCallScanner _throwPaths = throwPaths ?? throw new ArgumentNullException(nameof(throwPaths));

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
        // Each body's own instructions and loops, and, where callees are inlined into it, the calls it makes only on
        // the way to a throw, read on all cores.
        var inlining = new bool[functions.Count];
        foreach (var node in graph.CalleesFirst) inlining[node.Function] = !node.Inlined.IsEmpty;
        var own = OrderedParallel.Map(functions.Count, function =>
        {
            var body = functions[function].Body;
            return (Instructions: _instructions.Count(body), Loops: _loops.Count(body),
                ThrowPath: inlining[function] ? _throwPaths.Callees(body) : null);
        });
        // Each function's instructions and loops once the callees Binaryen inlines into it are in it, callees first.
        var size = new long[functions.Count];
        var nests = new long[functions.Count];
        var kept = new HashSet<int>();
        foreach (var node in graph.CalleesFirst)
        {
            var (instructions, loops, throwPath) = own[node.Function];
            bool CountsLoops(int callee) => !throwPath!.Contains((uint)(callee + functionImportCount));
            var total = instructions + node.Inlined.Sum(callee => size[callee]);
            var nested = loops + node.Inlined.Where(CountsLoops).Sum(callee => nests[callee]);
            if (total > CombinedInstructionLimit)
            {
                foreach (var callee in node.Inlined
                    .Where(callee => graph.SingleCaller[callee] && nests[callee] > 0 && CountsLoops(callee))
                    .OrderByDescending(callee => size[callee]).ThenBy(callee => callee))
                {
                    if (total <= CombinedInstructionLimit) break;
                    if (nested == nests[callee]) continue;
                    kept.Add(callee);
                    total -= size[callee];
                    nested -= nests[callee];
                }
            }
            size[node.Function] = total;
            nests[node.Function] = nested;
        }
        return kept;
    }
}
