// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

internal sealed class PureCallResolver(ICalledMethodResolver calledMethods, IPureMathCallClassifier pureCalls) : IPureCallResolver
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IPureMathCallClassifier _pureCalls = pureCalls ?? throw new ArgumentNullException(nameof(pureCalls));

    public MethodInstanceModel? Resolve(CilInstruction instruction) =>
        instruction.Operation == CilOperation.Call && _calledMethods.Resolve(instruction) is { } target && _pureCalls.IsPure(target)
            ? target
            : null;
}
