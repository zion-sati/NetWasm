// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core;

// A loop version's marks, InBoundsIndex.Of(index, array) and NonZeroAddress.Of(address), are calls that return their
// first argument and do nothing else: a proof reads one as a fact about that argument, and every other pass takes it
// as the value it returns.
public interface IVersionMarkReader
{
    // How many arguments the mark the instruction calls takes, the first of which it returns; 0 where it calls none.
    int Read(CilInstruction instruction);
}

public sealed class VersionMarkReader(IRuntimeIntrinsicRegistry intrinsics) : IVersionMarkReader
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public int Read(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        if (instruction.Operation != CilOperation.Call ||
            !_intrinsics.TryGetIntrinsic(CilOperands.MethodKey(instruction.Operand), out var intrinsic))
        {
            return 0;
        }
        return intrinsic switch
        {
            RuntimeIntrinsic.InBoundsIndex => 2,
            RuntimeIntrinsic.NonZeroAddress => 1,
            _ => 0,
        };
    }
}
