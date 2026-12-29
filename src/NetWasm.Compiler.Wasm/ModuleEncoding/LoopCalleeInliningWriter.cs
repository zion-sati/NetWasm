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
/// Decorator: has Binaryen inline a small function a loop calls where every call the function makes is on its way to a
/// throw, as an enumerator's Current is, which checks its position, calls a method that throws where the position is
/// wrong, and reads an element. Binaryen inlines a small function with several callers only if it makes no call at all,
/// so such a function stayed a call in every loop, though in a loop that goes on it makes none. It is given Binaryen's
/// function-level hint, which inlines it at each of its calls, those outside loops too, so only up to InstructionLimit
/// instructions, and only without a loop of its own and without a protected region. A call the loop makes on its own
/// way to a throw does not count as one from a loop. The methods it calls that no other function calls stay calls:
/// inlined into it, as Binaryen does with a function called once, they would be copied with it. A function with a hint
/// of its own keeps it.
/// </summary>
internal sealed class LoopCalleeInliningWriter(
    IFunctionInlineAnnotationWriter inner,
    IInliningGraphReader graphs,
    IWasmIndexOperandScanner operands,
    IWasmInstructionCounter instructions,
    IWasmLoopCounter loops,
    IWasmProtectedRegionScanner regions,
    IWasmThrowPathCallScanner throwPaths) : IFunctionInlineAnnotationWriter
{
    // The most instructions a function may have, before Binaryen optimizes it, to be inlined at each of its calls.
    internal const int InstructionLimit = 64;

    private const byte RefFunc = 0xD2;
    private const byte CallIndirect = 0x11;
    private const byte ReturnCallIndirect = 0x13;
    private const byte CallRef = 0x14;
    private const byte ReturnCallRef = 0x15;

    private readonly IFunctionInlineAnnotationWriter _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IInliningGraphReader _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IWasmIndexOperandScanner _operands = operands ?? throw new ArgumentNullException(nameof(operands));
    private readonly IWasmInstructionCounter _instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));
    private readonly IWasmLoopCounter _loops = loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly IWasmProtectedRegionScanner _regions = regions ?? throw new ArgumentNullException(nameof(regions));
    private readonly IWasmThrowPathCallScanner _throwPaths = throwPaths ?? throw new ArgumentNullException(nameof(throwPaths));

    public void Write(IWasmBinaryWriter output, IReadOnlyList<WasmFunctionDefinition> functions, int functionImportCount)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentOutOfRangeException.ThrowIfNegative(functionImportCount);
        var hinted = Hinted(functions, functionImportCount);
        _inner.Write(output, hinted.Count == 0 ? functions : Hint(functions, functionImportCount, hinted), functionImportCount);
    }

    // The functions to hint, by their index among the definitions, with the functions each calls, imports counted.
    private Dictionary<int, IReadOnlySet<uint>> Hinted(IReadOnlyList<WasmFunctionDefinition> functions, int functionImportCount)
    {
        var facts = OrderedParallel.Map(functions.Count, function => _regions.Scan(functions[function].Body));
        var candidates = new Dictionary<uint, IReadOnlySet<uint>>();
        foreach (var callee in facts.SelectMany(body => body.CalledInLoops).Where(callee => callee >= functionImportCount).Distinct())
        {
            var function = (int)callee - functionImportCount;
            if (!facts[function].HoldsTryTable && ThrowingCallees(functions[function]) is { } throwing) candidates.Add(callee, throwing);
        }
        // Of these, the ones some loop calls where it may go on; most programs have none to look for.
        var hinted = new Dictionary<int, IReadOnlySet<uint>>();
        for (var function = 0; function < functions.Count && candidates.Count != 0; function++)
        {
            var called = facts[function].CalledInLoops;
            if (!called.Any(candidates.ContainsKey)) continue;
            foreach (var callee in called.Except(_throwPaths.Callees(functions[function].Body)))
            {
                if (candidates.Remove(callee, out var throwing)) hinted.Add((int)callee - functionImportCount, throwing);
            }
        }
        return hinted;
    }

    // The functions a small function without loops calls, imports counted, if it calls some and all on its way to a
    // throw; else null.
    private IReadOnlySet<uint>? ThrowingCallees(WasmFunctionDefinition function)
    {
        var body = function.Body;
        if (function.IsNoInlining || function.IsAggressiveInlining || _instructions.Count(body) > InstructionLimit ||
            _loops.Count(body) != 0)
        {
            return null;
        }
        var throwing = _throwPaths.Callees(body);
        if (throwing.Count == 0) return null;
        foreach (var operand in _operands.Scan(body))
        {
            var opcode = body[operand.Offset - 1];
            if (opcode is CallIndirect or ReturnCallIndirect or CallRef or ReturnCallRef ||
                operand.Space == WasmIndexSpace.Function && opcode != RefFunc && !throwing.Contains(operand.Index))
            {
                return null;
            }
        }
        return throwing;
    }

    private IReadOnlyList<WasmFunctionDefinition> Hint(
        IReadOnlyList<WasmFunctionDefinition> functions, int functionImportCount, Dictionary<int, IReadOnlySet<uint>> hinted)
    {
        var singleCaller = _graphs.Read(functions, functionImportCount).SingleCaller;
        var kept = hinted.Values.SelectMany(callees => callees).Where(callee => callee >= functionImportCount)
            .Select(callee => (int)callee - functionImportCount).Where(callee => singleCaller[callee]).ToHashSet();
        return
        [
            .. functions.Select((function, index) =>
                hinted.ContainsKey(index) ? function with { IsAggressiveInlining = true }
                : kept.Contains(index) ? function with { IsNoInlining = true }
                : function),
        ];
    }
}
