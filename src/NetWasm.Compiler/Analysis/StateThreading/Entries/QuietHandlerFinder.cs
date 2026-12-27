// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// Starts from every handler that could be one and leaves out those that store a local other code reads. The code of one
// left out is such other code, so each handler's code is gone through once more at most.
internal sealed class QuietHandlerFinder(INonThrowingInstructionClassifier quiet) : IQuietHandlerFinder
{
    private readonly INonThrowingInstructionClassifier _quiet = quiet ?? throw new ArgumentNullException(nameof(quiet));

    public ImmutableArray<CilExceptionRegion> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!body.ExceptionRegions.Any(CanBeOne)) return [];
        var code = body.Instructions;
        var indices = InstructionSpans.Indices(body);
        var handlers = body.ExceptionRegions.Where(CanBeOne)
            .Select(region => new Handler(region, indices[region.HandlerOffset], indices.GetValueOrDefault(region.HandlerOffset + region.HandlerLength, code.Length)))
            .Where(handler => Code(handler).All(index => IsQuiet(code[index]))).ToHashSet();
        var storing = handlers.SelectMany(handler => Code(handler).Where(index => code[index].Operation == CilOperation.StoreLocal)
            .Select(index => (Local: Local(code[index]), handler))).ToLookup(static store => store.Local, static store => store.handler);

        // How many of the handlers each instruction is in: none for the code that runs without them.
        var inside = new int[code.Length];
        foreach (var index in handlers.SelectMany(Code)) inside[index]++;
        var read = new Stack<int>(Enumerable.Range(0, code.Length).Where(index => inside[index] == 0 && Reads(code[index])).Select(index => Local(code[index])));
        while (read.TryPop(out var local))
        {
            foreach (var index in storing[local].Where(handlers.Remove).SelectMany(Code))
            {
                if (--inside[index] == 0 && Reads(code[index])) read.Push(Local(code[index]));
            }
        }
        return [.. handlers.OrderBy(static handler => handler.Start).ThenBy(static handler => handler.End).Select(static handler => handler.Region)];
    }

    private static bool CanBeOne(CilExceptionRegion region) => region.Kind is CilExceptionRegionKind.Finally or CilExceptionRegionKind.Fault;

    private static IEnumerable<int> Code(Handler handler) => Enumerable.Range(handler.Start, handler.End - handler.Start);

    // A branch back could run for ever, and the method can still read its arguments.
    private bool IsQuiet(CilInstruction instruction) =>
        instruction.Operation == CilOperation.EndFinally ||
        instruction.Operation != CilOperation.StoreArgument && _quiet.Classify(instruction.Operation) &&
            (instruction.Operand is not CilOperand.BranchTarget { Offset: var target } || target > instruction.Offset);

    private static bool Reads(CilInstruction instruction) => instruction.Operation is CilOperation.LoadLocal or CilOperation.LoadLocalAddress;

    private static int Local(CilInstruction instruction) => ((CilOperand.Index)instruction.Operand).Value;

    // A handler's code by the places of its instructions, the end left out.
    private sealed record Handler(CilExceptionRegion Region, int Start, int End);
}
