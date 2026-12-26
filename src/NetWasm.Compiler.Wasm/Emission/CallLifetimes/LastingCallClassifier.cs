// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.CallLifetimes;

// The calls to count on: a runtime intrinsic is lowered in place, most of them to instructions without a call, so
// nothing is gained from what would only pay off around one.
internal sealed class LastingCallClassifier(
    ICallingInstructionClassifier calls,
    IRuntimeIntrinsicRegistry intrinsics) : ICallingInstructionClassifier
{
    private readonly ICallingInstructionClassifier _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public bool Calls(CilInstruction instruction) =>
        _calls.Calls(instruction) &&
        !(instruction.Operation is CilOperation.Call or CilOperation.CallVirtual &&
            _intrinsics.TryGetIntrinsic(CilOperands.MethodKey(instruction.Operand), out _));
}
