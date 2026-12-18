// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Inlining;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.ModuleEncoding;

/// <summary>
/// Decorator: has Binaryen inline a function into its one caller as it did before the optimizer copied the calls of
/// that caller. Binaryen inlines a function with one call, up to its one-caller size limit. A rewrite that copies code
/// (a loop's tested copy and the method's twin, an unrolled loop, a cloned finally) turns one call of the program as
/// read into several, and the function stays a call in each copy. Such a function is given Binaryen's function-level
/// hint, which inlines it at each of its calls, where every call is a copy of one call of the program as read
/// (WasmFunctionDefinition.CallSites) made by one function and its twins, or, for calls whose site was not kept, where
/// it is called once outside loop twins and otherwise only from that caller's twin. The hint passes over Binaryen's
/// limit, so it is given only within it, counted as Binaryen counts after inlining callees first: the function's
/// instructions and those of every function inlined into it, a callee once for each call. It is not given to a function
/// taken as a value (ref.func), which Binaryen does not inline by its one caller either, nor to one with a hint of its
/// own. A twin's calls count as its caller's where that one function calls it and compiles the method the twin copies;
/// a twin called from anywhere else is a caller of its own.
/// </summary>
internal sealed class CopiedCallInliningWriter(
    IFunctionInlineAnnotationWriter inner,
    IWasmIndexOperandScanner scanner,
    IWasmInstructionCounter counter) : IFunctionInlineAnnotationWriter
{
    private const byte RefFunc = 0xD2;
    private const int None = -1;
    private const int Several = -2;
    private const int Bound = BinaryenInliningLimits.OneCallerMaxFunctionSize;
    private readonly IFunctionInlineAnnotationWriter _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IWasmIndexOperandScanner _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));
    private readonly IWasmInstructionCounter _counter = counter ?? throw new ArgumentNullException(nameof(counter));

    public void Write(IWasmBinaryWriter output, IReadOnlyList<WasmFunctionDefinition> functions, int functionImportCount)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentOutOfRangeException.ThrowIfNegative(functionImportCount);
        var hinted = Hint(functions, functionImportCount);
        _inner.Write(output, hinted.Count == 0
            ? functions
            : [.. functions.Select((function, index) => hinted.Contains(index) ? function with { IsAggressiveInlining = true } : function)],
            functionImportCount);
    }

    // The defined functions to hint, by their index among the definitions.
    internal HashSet<int> Hint(IReadOnlyList<WasmFunctionDefinition> functions, int functionImportCount)
    {
        var count = functions.Count;
        // Every call by its callee, the calls of each function from first[function] to first[function + 1].
        var callees = new List<int>();
        var sites = new List<long>();
        var first = new int[count + 1];
        var calls = new int[count];
        var caller = new int[count]; // A function's one caller, None or Several.
        var referenced = new bool[count];
        Array.Fill(caller, None);
        // The bodies' index operands, read on all cores and taken in function order below.
        var scanned = OrderedParallel.Map(count, function => _scanner.Scan(functions[function].Body));
        for (var function = 0; function < count; function++)
        {
            first[function] = callees.Count;
            var body = functions[function].Body;
            var known = functions[function].CallSites;
            var made = 0;
            foreach (var operand in scanned[function])
            {
                if (operand.Space != WasmIndexSpace.Function) continue;
                var callee = (long)operand.Index - functionImportCount;
                if (body[operand.Offset - 1] == RefFunc)
                {
                    if (callee >= 0 && callee < count) referenced[callee] = true;
                    continue;
                }
                var key = known.IsEmpty || made >= known.Length ? 0 : known[made];
                made++;
                if (callee < 0 || callee >= count) continue;
                callees.Add((int)callee);
                sites.Add(key);
                calls[callee]++;
                caller[callee] = caller[callee] == None || caller[callee] == function ? function : Several;
            }
            if (!known.IsEmpty && made != known.Length)
            {
                throw new InvalidOperationException(
                    $"Function {functions[function].Name} makes {made} calls but names the sites of {known.Length}.");
            }
        }
        first[count] = callees.Count;

        int Owner(int function) =>
            functions[function].Method is { } method && LoopTwins.IsTwin(method) && caller[function] >= 0 &&
            functions[caller[function]].Method == LoopTwins.Original(method)
                ? caller[function]
                : function;

        // Each function's one call outside twins (its caller, None or Several), the one function whose twins call it
        // otherwise (None or Several), the one function that, with its twins, makes all its calls (None or Several),
        // and the one call of the program as read they all make (0 for none or several).
        var outside = new int[count];
        var twinned = new int[count];
        var owners = new int[count];
        var site = new long[count];
        var mixed = new bool[count];
        Array.Fill(outside, None);
        Array.Fill(twinned, None);
        Array.Fill(owners, None);
        for (var function = 0; function < count; function++)
        {
            var owner = Owner(function);
            for (var at = first[function]; at < first[function + 1]; at++)
            {
                var callee = callees[at];
                if (owner == function)
                    outside[callee] = outside[callee] == None ? function : Several;
                else
                    twinned[callee] = twinned[callee] == None || twinned[callee] == owner ? owner : Several;
                owners[callee] = owners[callee] == None || owners[callee] == owner ? owner : Several;
                mixed[callee] |= sites[at] == 0 || site[callee] != 0 && site[callee] != sites[at];
                site[callee] = sites[at];
            }
        }

        // Called from one function and its twins, at one call of the program as read: once outside the twins and
        // otherwise from the twins, or at copies of one call wherever they are.
        bool Candidate(int function) =>
            (outside[function] >= 0 && twinned[function] == outside[function] && outside[function] != function ||
                calls[function] > 1 && owners[function] >= 0 && owners[function] != function && !mixed[function]) &&
            !referenced[function] && !functions[function].IsNoInlining && !functions[function].IsAggressiveInlining;

        // Sizes after inlining, callees first, from the candidates down; a size past the bound counts as Bound + 1.
        var size = new int[count];
        var state = new byte[count]; // 0 unvisited, 1 in progress, 2 done
        var hinted = new HashSet<int>();
        bool MayInline(int function) => !functions[function].IsNoInlining &&
            (functions[function].IsAggressiveInlining || Candidate(function) || calls[function] == 1 && !referenced[function]);
        // A function the walk finished is one that may be inlined.
        bool Inlines(int function) => state[function] == 2 && (functions[function].IsAggressiveInlining ||
            hinted.Contains(function) || calls[function] == 1 && size[function] <= Bound);
        var stack = new Stack<(int Function, bool Expanded)>();
        for (var root = 0; root < count; root++)
        {
            if (state[root] != 0 || !Candidate(root)) continue;
            stack.Push((root, false));
            while (stack.Count != 0)
            {
                var (function, expanded) = stack.Pop();
                if (!expanded)
                {
                    if (state[function] != 0) continue;
                    state[function] = 1;
                    stack.Push((function, true));
                    for (var at = first[function]; at < first[function + 1]; at++)
                    {
                        if (state[callees[at]] == 0 && MayInline(callees[at])) stack.Push((callees[at], false));
                    }
                    continue;
                }
                long total = _counter.Count(functions[function].Body);
                for (var at = first[function]; at < first[function + 1] && total <= Bound; at++)
                {
                    if (callees[at] != function && Inlines(callees[at])) total += size[callees[at]];
                }
                size[function] = (int)Math.Min(total, Bound + 1);
                state[function] = 2;
                if (Candidate(function) && size[function] <= Bound) hinted.Add(function);
            }
        }
        return hinted;
    }
}
