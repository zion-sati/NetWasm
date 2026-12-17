// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.ModuleEncoding;

/// <summary>
/// Reads a module's inlining graph from the function indices its bodies encode: each is a call of that function but a
/// ref.func's, which makes the function a value, and a function's calls of itself and of imports are not inlined.
/// </summary>
internal sealed class InliningGraphReader(IWasmIndexOperandScanner scanner) : IInliningGraphReader
{
    private const byte RefFunc = 0xD2;

    private readonly IWasmIndexOperandScanner _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));

    public InliningGraph Read(IReadOnlyList<WasmFunctionDefinition> functions, int functionImportCount)
    {
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentOutOfRangeException.ThrowIfNegative(functionImportCount);
        var count = functions.Count;
        // Each body's references to defined functions, read on all cores and taken in function order below.
        var references = OrderedParallel.Map(count, caller => References(functions[caller].Body, functionImportCount, count));
        var callees = new List<int>?[count];
        var calls = new int[count];
        var referenced = new bool[count];
        for (var caller = 0; caller < count; caller++)
        {
            foreach (var reference in references[caller])
            {
                // A ref.func makes the function a value; Binaryen inlines no such function by its one caller.
                if (reference < 0)
                {
                    referenced[~reference] = true;
                    continue;
                }
                calls[reference]++;
                if (reference != caller)
                    (callees[caller] ??= []).Add(reference);
            }
        }

        // A hinted function is inlined at each call, a function taken as a value (ref.func) by no one caller.
        bool Inlined(int function) => !functions[function].IsNoInlining &&
            (functions[function].IsAggressiveInlining || calls[function] == 1 && !referenced[function]);

        // Each function after the callees Binaryen inlines into it, by a depth-first walk of the inlined calls.
        var order = ImmutableArray.CreateBuilder<InliningGraphNode>(count);
        var state = new byte[count]; // 0 unvisited, 1 in progress, 2 done
        var stack = new Stack<(int Function, bool Expanded)>();
        for (var root = 0; root < count; root++)
        {
            if (state[root] != 0) continue;
            stack.Push((root, false));
            while (stack.Count != 0)
            {
                var (function, expanded) = stack.Pop();
                if (!expanded)
                {
                    if (state[function] != 0) continue;
                    state[function] = 1;
                    stack.Push((function, true));
                    foreach (var callee in callees[function] ?? [])
                    {
                        if (state[callee] == 0 && Inlined(callee)) stack.Push((callee, false));
                    }
                    continue;
                }
                order.Add(new InliningGraphNode(
                    function,
                    [.. (callees[function] ?? []).Where(callee => Inlined(callee) && state[callee] == 2)]));
                state[function] = 2;
            }
        }
        return new InliningGraph(
            order.MoveToImmutable(),
            [.. Enumerable.Range(0, count).Select(function =>
                Inlined(function) && !functions[function].IsAggressiveInlining)]);
    }

    // The defined functions a body names, in body order: a call's callee, or the complement of a function a ref.func
    // takes as a value.
    private int[] References(byte[] body, int functionImportCount, int count)
    {
        var references = new List<int>();
        foreach (var operand in _scanner.Scan(body))
        {
            var callee = (long)operand.Index - functionImportCount;
            if (operand.Space != WasmIndexSpace.Function || callee < 0 || callee >= count) continue;
            references.Add(body[operand.Offset - 1] == RefFunc ? ~(int)callee : (int)callee);
        }
        return [.. references];
    }
}
