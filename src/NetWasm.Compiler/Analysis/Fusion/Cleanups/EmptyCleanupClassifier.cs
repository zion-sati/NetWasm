// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

internal sealed class EmptyCleanupClassifier(
    ICalledMethodResolver calledMethods, IExactTargetResolver targets, ICalleeMethodBodyReader bodies) : IEmptyCleanupClassifier
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IExactTargetResolver _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly ICalleeMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));

    public bool IsEmpty(CilInstruction call, CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return call.Operation == CilOperation.CallVirtual && _calledMethods.Resolve(call) is { } declared &&
            _targets.Resolve(declared, type) is { } target && _bodies.TryReadMethodBody(target, out var body) &&
            body.Instructions.All(static instruction => instruction.Operation is CilOperation.Nop or CilOperation.Return);
    }
}
