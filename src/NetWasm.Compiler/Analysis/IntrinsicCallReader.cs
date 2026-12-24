// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class IntrinsicCallReader(ICalledMethodResolver calledMethods, IRuntimeIntrinsicRegistry intrinsics) : IIntrinsicCallReader
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ??
        throw new ArgumentNullException(nameof(calledMethods));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ??
        throw new ArgumentNullException(nameof(intrinsics));

    public IntrinsicCall? Read(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return instruction.Operation == CilOperation.Call && _calledMethods.Resolve(instruction) is { } callee &&
            _intrinsics.TryGetIntrinsic(callee.Definition.Key, out var intrinsic)
                ? new(callee, intrinsic)
                : null;
    }
}
