// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.Constants;

// The box of a nullable value may be null, whatever class it has where it is not.
internal sealed class NewObjectTypeReader(ICreatedTypeReader created, INullableTypeResolver nullableTypes) : INewObjectTypeReader
{
    private readonly ICreatedTypeReader _created = created ?? throw new ArgumentNullException(nameof(created));
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));

    public CliTypeIdentity? Read(CilMethodBody body, CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(instruction);
        return instruction is { Operation: CilOperation.Box, Operand: CilOperand.TypeIdentity { Value: var boxed } } &&
            (boxed.ContainsGenericParameters || _nullableTypes.Resolve(boxed) is not null)
                ? null
                : _created.Read(body, instruction);
    }
}
