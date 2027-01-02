// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.Allocations;

internal sealed class BoxedStructReader(INullableTypeResolver nullableTypes) : IBoxedStructReader
{
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));

    public CliTypeIdentity? Read(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return instruction is { Operation: CilOperation.Box, Operand: CilOperand.TypeIdentity { Value: { IsValueType: true, ContainsGenericParameters: false } type } } &&
            _nullableTypes.Resolve(type) is null
                ? type
                : null;
    }
}
