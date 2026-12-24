// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;

// Try blocks with catch, finally and fault handlers move. These do not:
// - A filter, which runs in the first pass of exception dispatch, before the frames between it and the throw unwind.
// - A synchronized method, whose lock .NET's JIT keeps in a frame of its own, and a runtime async method, whose regions
//   restore state that belongs to its activation.
// - A catch of a type named by the method's own generic parameters: the body moves only when closed, as its operands do.
// - A return inside a region, which IL cannot hold: it would become a branch out of the region.
internal sealed class ProtectedCalleeClassifier : IProtectedCalleeClassifier
{
    public bool Supports(MethodInstanceModel method, CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(body);
        return !method.Definition.IsSynchronized && !method.Definition.IsRuntimeAsync &&
            body.ExceptionRegions.All(static region => region.Kind != CilExceptionRegionKind.Filter &&
                region.CatchTypeIdentity is not { ContainsGenericParameters: true }) &&
            !body.Instructions.Any(instruction => instruction.Operation == CilOperation.Return &&
                body.ExceptionRegions.Any(region => Holds(region, instruction.Offset)));
    }

    private static bool Holds(CilExceptionRegion region, int offset) =>
        region.Protects(offset) ||
        offset >= region.HandlerOffset && offset < region.HandlerOffset + region.HandlerLength;
}
