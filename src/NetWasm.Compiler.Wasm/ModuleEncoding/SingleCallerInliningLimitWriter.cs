// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.ModuleEncoding;

/// <summary>
/// Decorator: keeps Binaryen's single-caller inlining within its own combined-size limit before the hints are
/// written. Binaryen inlines every function that has one caller, and every function hinted to inline at each of its
/// calls, and it checks its limit on the size of a function after inlining for each inlining against the caller's size
/// before the round. A caller of thousands of single-caller functions, such as a dispatch over every override of a
/// virtual method, therefore absorbs them all in one round: DocumentFormat.OpenXml's metadata dispatch grew to 12 MB,
/// over the engines' 7,654,321-byte limit for a function. Where a function and the functions it would absorb,
/// transitively, exceed the limit, the largest of them are marked never-inline until the rest fit; they stay calls.
/// </summary>
internal sealed class SingleCallerInliningLimitWriter(
    IFunctionInlineAnnotationWriter inner,
    IInliningGraphReader graphs) : IFunctionInlineAnnotationWriter
{
    /// <summary>Binaryen's --inline-max-combined-binary-size default.</summary>
    internal const long CombinedSizeLimit = 400 * 1024;

    private readonly IFunctionInlineAnnotationWriter _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IInliningGraphReader _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));

    public void Write(IWasmBinaryWriter output, IReadOnlyList<WasmFunctionDefinition> functions, int functionImportCount)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentOutOfRangeException.ThrowIfNegative(functionImportCount);
        // A module whose whole code fits cannot grow a function past the limit.
        if (functions.Sum(function => (long)function.Body.Length) <= CombinedSizeLimit)
        {
            _inner.Write(output, functions, functionImportCount);
            return;
        }
        var limited = Limit(functions, functionImportCount);
        _inner.Write(output, limited.Count == 0
            ? functions
            : [.. functions.Select((function, index) => limited.Contains(index) ? function with { IsNoInlining = true } : function)],
            functionImportCount);
    }

    // The defined functions to mark never-inline, by their index among the definitions.
    internal HashSet<int> Limit(IReadOnlyList<WasmFunctionDefinition> functions, int functionImportCount)
    {
        // What each function weighs once the callees Binaryen inlines into it are in it, computed callees first.
        var absorbed = new long[functions.Count];
        var limited = new HashSet<int>();
        foreach (var node in _graphs.Read(functions, functionImportCount).CalleesFirst)
        {
            var inlined = node.Inlined.Select(callee => (Callee: callee, Size: absorbed[callee])).ToList();
            var total = functions[node.Function].Body.Length + inlined.Sum(entry => entry.Size);
            if (total > CombinedSizeLimit)
            {
                foreach (var (callee, size) in inlined.OrderByDescending(entry => entry.Size).ThenBy(entry => entry.Callee))
                {
                    if (total <= CombinedSizeLimit) break;
                    limited.Add(callee);
                    total -= size;
                }
            }
            absorbed[node.Function] = total;
        }
        return limited;
    }
}
