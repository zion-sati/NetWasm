// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// Where a run of a body with finally, fault and catch handlers goes on when it leaves a protected block or throws. The runner
// asks for the next offset after each leave, throw and endfinally; an exception nothing catches ends the run.
internal sealed class HandlerRun(CilMethodBody body)
{
    // The handlers still to run, innermost first, and where the run goes on after them: null where nothing catches.
    private readonly Stack<(Queue<CilExceptionRegion> Handlers, CilExceptionRegion Current, int? Target)> _unwinding = [];

    public int? Leave(int offset, int target) =>
        Unwind([.. Around(offset).Where(region => region.Kind == CilExceptionRegionKind.Finally && !InTry(region, target))], target);

    public int? Throw(int offset)
    {
        // A handler the exception leaves does not go on.
        while (_unwinding.TryPeek(out var active) && !Around(offset).Any(region => Within(region, active.Current))) _unwinding.Pop();
        var around = Around(offset).ToArray();
        var caught = Array.FindIndex(around, static region => region.Kind == CilExceptionRegionKind.Catch);
        return Unwind(caught < 0 ? around : around[..caught], caught < 0 ? null : around[caught].HandlerOffset);
    }

    public int? EndHandler()
    {
        var (handlers, _, target) = _unwinding.Pop();
        return Unwind(handlers, target);
    }

    private int? Unwind(IEnumerable<CilExceptionRegion> handlers, int? target)
    {
        var left = new Queue<CilExceptionRegion>(handlers);
        if (!left.TryDequeue(out var next)) return target;
        _unwinding.Push((left, next, target));
        return next.HandlerOffset;
    }

    private IEnumerable<CilExceptionRegion> Around(int offset) =>
        body.ExceptionRegions.Where(region => InTry(region, offset)).OrderBy(static region => region.TryLength);

    private static bool InTry(CilExceptionRegion region, int offset) => offset >= region.TryOffset && offset < region.TryOffset + region.TryLength;

    private static bool Within(CilExceptionRegion inner, CilExceptionRegion handler) =>
        inner.TryOffset >= handler.HandlerOffset && inner.TryOffset < handler.HandlerOffset + handler.HandlerLength;
}
