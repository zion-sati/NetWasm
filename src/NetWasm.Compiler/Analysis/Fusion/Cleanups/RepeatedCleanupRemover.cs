// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

// An iterator's MoveNext disposes the iterator when it throws, and so does the finally of the foreach around it. Once both
// are one method the inner handler keeps the loop's every element in a protected block of its own. Without it the finally
// does the same work: nothing runs between the two, and where the first cleanup has run, the second does nothing.
internal sealed class RepeatedCleanupRemover(
    ICleanedObjectReader objects, IRepeatableCleanupDecider repeatable, IExceptionRegionRemover regions) : IRepeatedCleanupRemover
{
    private readonly ICleanedObjectReader _objects = objects ?? throw new ArgumentNullException(nameof(objects));
    private readonly IRepeatableCleanupDecider _repeatable = repeatable ?? throw new ArgumentNullException(nameof(repeatable));
    private readonly IExceptionRegionRemover _regions = regions ?? throw new ArgumentNullException(nameof(regions));

    public CilMethodBody Remove(CilMethodBody body, ImmutableArray<CleanupCall> calls)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (calls.IsEmpty) return body;
        var waiting = calls.DistinctBy(Key).ToDictionary(Key);
        var repeated = body.ExceptionRegions.Where(region => region.Kind == CilExceptionRegionKind.Fault &&
            Cleanup(body, region) is { } key && waiting.TryGetValue(key, out var call) && Repeats(body, region, call)).ToArray();
        return repeated.Length == 0 ? body : _regions.Remove(body, repeated);
    }

    private static (int Local, string Method) Key(CleanupCall call) => (call.Local, call.Method.CanonicalName);

    // What a handler cleans that does nothing else.
    private static (int Local, string Method)? Cleanup(CilMethodBody body, CilExceptionRegion fault) =>
        Handler(body, fault).Take(4).ToArray() is
            [
            { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } },
            { Operation: CilOperation.Call or CilOperation.CallVirtual, Operand: CilOperand.MethodInstance { Value: var called } },
            { Operation: CilOperation.EndFinally },
            ] ? (local, called.CanonicalName) : null;

    private bool Repeats(CilMethodBody body, CilExceptionRegion fault, CleanupCall call) =>
        Around(body, fault) is { Kind: CilExceptionRegionKind.Finally } around && StartsWith([.. Handler(body, around)], call) &&
        // The handler's nops are followed by more of the method.
        body.Instructions[^1].Offset >= fault.HandlerOffset + fault.HandlerLength &&
        _objects.Read(body, call.Local, around) is { } type && _repeatable.IsRepeatable(call.Method, type);

    // The innermost region that protects the fault's protected block.
    private static CilExceptionRegion? Around(CilMethodBody body, CilExceptionRegion fault) => body.ExceptionRegions
        .Where(region => region != fault && region.TryOffset <= fault.TryOffset &&
            region.TryOffset + region.TryLength >= fault.TryOffset + fault.TryLength)
        .MinBy(static region => region.TryLength);

    // The cleanup, after a test for null at most, and nothing that reads the object after it.
    private static bool StartsWith(CilInstruction[] handler, CleanupCall call)
    {
        var start = handler is [var tested, { Operation: CilOperation.BranchIfFalse }, ..] && Loads(tested, call.Local) ? 2 : 0;
        return handler.Length > start + 1 && Loads(handler[start], call.Local) && Cleans(handler[start + 1], call) &&
            !handler.Skip(start + 2).Any(instruction => Loads(instruction, call.Local));
    }

    // The handler's code, from where it starts: no handler costs a walk over the whole method.
    private static IEnumerable<CilInstruction> Handler(CilMethodBody body, CilExceptionRegion region)
    {
        for (var index = CilInstructionIndex.At(body.Instructions, region.HandlerOffset);
             index < body.Instructions.Length && region.Handles(body.Instructions[index].Offset); index++)
        {
            if (body.Instructions[index].Operation != CilOperation.Nop) yield return body.Instructions[index];
        }
    }

    private static bool Loads(CilInstruction instruction, int local) =>
        instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var loaded } } && loaded == local;

    private static bool Cleans(CilInstruction instruction, CleanupCall call) =>
        instruction is { Operation: CilOperation.Call or CilOperation.CallVirtual, Operand: CilOperand.MethodInstance { Value: var called } } &&
        called.CanonicalName == call.Method.CanonicalName;
}
