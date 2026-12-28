// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IEmptyFinallyRemover : IMethodRewriteRule;

// A finally or fault handler left with nothing to run, as an inlined empty
// Dispose leaves the one around a foreach over a struct enumerator, protects
// nothing. Nor does a catch or a fault handler around a protected block that cannot throw, as a
// runtime-async method's own catch is once its body has no call (an empty async
// method): no exception reaches it. Without its region a throw inside the try
// reaches no handler in the method, so it is no point at which the method's
// references must be published (a catch's exception local no longer needs a
// root frame on every call), and the planners that skip methods with exception
// regions consider the method. .NET's JIT removes empty finallys the same way.
internal sealed class EmptyFinallyRemover(
    bool enabled, INonThrowingInstructionClassifier quiet, IExceptionRegionRemover regions) : IEmptyFinallyRemover
{
    private readonly INonThrowingInstructionClassifier _quiet = quiet ?? throw new ArgumentNullException(nameof(quiet));
    private readonly IExceptionRegionRemover _regions = regions ?? throw new ArgumentNullException(nameof(regions));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled) return body;
        var empty = body.ExceptionRegions.Where(region => IsEmpty(body, region) || CatchesNothing(body, region)).ToArray();
        return empty.Length == 0 ? body : _regions.Remove(body, empty);
    }

    // A handler that runs no code and is followed by more of the method, so
    // its nops do not fall off the end.
    private static bool IsEmpty(CilMethodBody body, CilExceptionRegion region) =>
        region.Kind is CilExceptionRegionKind.Finally or CilExceptionRegionKind.Fault &&
        body.Instructions.Any(instruction => instruction.Offset >= region.HandlerOffset + region.HandlerLength) &&
        body.Instructions
            .Where(instruction => region.Handles(instruction.Offset))
            .All(instruction => instruction.Operation is CilOperation.Nop or CilOperation.EndFinally);

    // A catch (not a filter, whose code could run) or a fault handler whose protected block holds no other region and only instructions
    // that cannot throw, followed by more of the method as an empty handler is.
    private bool CatchesNothing(CilMethodBody body, CilExceptionRegion region) =>
        region.Kind is CilExceptionRegionKind.Catch or CilExceptionRegionKind.Fault &&
        body.Instructions.Any(instruction => instruction.Offset >= region.HandlerOffset + region.HandlerLength) &&
        !body.ExceptionRegions.Any(other =>
            other.TryOffset != region.TryOffset && region.Protects(other.TryOffset) ||
            region.Protects(other.HandlerOffset)) &&
        body.Instructions
            .Where(instruction => region.Protects(instruction.Offset))
            .All(instruction => _quiet.Classify(instruction.Operation));
}
