// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.IdempotentLoops;

internal sealed class BlockWriteOperandReader(IRuntimeIntrinsicRegistry intrinsics) : IBlockWriteOperandReader
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public BlockWriteOperands? Read(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return instruction.Operation switch
        {
            CilOperation.InitializeBlock => new(0, null),
            CilOperation.CopyBlock => new(0, 1),
            CilOperation.Call when _intrinsics.TryGetIntrinsic(CilOperands.MethodKey(instruction.Operand), out var intrinsic) =>
                intrinsic switch
                {
                    RuntimeIntrinsic.NativeMemoryFill => new(0, null),
                    // NativeMemory.Copy(source, destination, byteCount)
                    RuntimeIntrinsic.NativeMemoryCopy => new(1, 0),
                    _ => null,
                },
            _ => null,
        };
    }
}
