// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.ImplicitThrows;

// A failed check throws through managed.throw, passing its exception kind's tag. wasm-opt folds a run of identical
// throws into one only when they are big enough to pay for the block it adds, and each throw left as an if arm splits
// the straight-line code its local CSE reuses values across. So each function's throws inside its blocks, loops and
// ifs branch to one block per kind (IImplicitThrowTailRewriter; IImplicitThrowTailScanner says which throws stay), and
// each block calls the kind's throw function, managed.throw.<kind>, which passes managed.throw the tag: with no
// argument to pass, the throw holds no register at the check. A throw function is never inlined, and only the kinds
// some function folds have one. Like managed.throw, it enters no stack-trace frame, so a trace starts at the method
// whose check failed. A throw left unfolded still throws through managed.throw.
internal sealed class ImplicitThrowFolder(IGeneratedFunctionWriterFactory writers, ITargetLayout layouts,
    IImplicitThrowTailScanner scanner, IImplicitThrowTailRewriter rewriter) : IImplicitThrowFolder
{
    private readonly IImplicitThrowTailScanner _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));
    private readonly IImplicitThrowTailRewriter _rewriter = rewriter ?? throw new ArgumentNullException(nameof(rewriter));
    private readonly IGeneratedFunctionWriterFactory _writers = writers ?? throw new ArgumentNullException(nameof(writers));
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    public void Fold(List<WasmFunctionDefinition> functions, int importedFunctionCount, OptionalFunctionIndex throwFunction)
    {
        ArgumentNullException.ThrowIfNull(functions);
        if (!throwFunction.IsPresent) return;
        var throwIndex = throwFunction.Value;
        var scans = new ImplicitThrowTailScan[functions.Count];
        var failures = new InvalidDataException?[functions.Count];
        Parallel.For(0, functions.Count, function =>
        {
            try
            {
                scans[function] = _scanner.Scan(functions[function].Body, throwIndex);
            }
            catch (InvalidDataException failure)
            {
                failures[function] = failure;
            }
        });
        // The first function's failure, whichever thread met it first.
        for (var function = 0; function < failures.Length; function++)
        {
            if (failures[function] is { } failure)
            {
                throw new InvalidOperationException(
                    $"The throws of function {functions[function].Name} cannot be folded: {failure.Message}", failure);
            }
        }
        var kinds = scans.SelectMany(static scan => scan.Tails).Select(static tail => tail.Kind).Distinct().Order().ToArray();
        if (kinds.Length == 0) return;
        var kindFunctions = kinds
            .Select((kind, index) => (kind, Index: importedFunctionCount + functions.Count + index))
            .ToDictionary(static pair => pair.kind, static pair => pair.Index);
        var folded = new FoldedBody?[functions.Count];
        Parallel.For(0, functions.Count, function =>
        {
            if (scans[function].Tails.IsEmpty) return;
            folded[function] = _rewriter.Rewrite(
                functions[function].Body, scans[function], kindFunctions, functions[function].CallSites);
        });
        for (var function = 0; function < folded.Length; function++)
        {
            if (folded[function] is { } body)
            {
                functions[function] = functions[function] with { Body = body.Body, CallSites = body.CallSites };
            }
        }
        functions.AddRange(kinds.Select(kind => KindThrow(kind, throwIndex)));
    }

    // managed.throw.<kind>: passes managed.throw the kind's tag.
    private WasmFunctionDefinition KindThrow(ManagedExceptionKind kind, int throwFunction)
    {
        var code = _writers.Create();
        code.Bytes.Write([0]);
        var tag = RuntimeExceptionGetters.Tag(kind);
        code.Instructions.Write(_layouts.Target.UsesMemory64
            ? WasmInstruction.WithOperand(WasmOpcodes.I64Constant, WasmInstructionOperand.Signed64(tag))
            : WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(tag)));
        code.Instructions.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)throwFunction)));
        code.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
        code.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        return new(Name(kind), WasmFunctionType.Create(CliValueKind.Void), code.Snapshots.Read())
        {
            IsNoInlining = true,
        };
    }

    internal static string Name(ManagedExceptionKind kind) => "managed.throw." + kind;
}
