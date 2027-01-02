// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;

internal sealed class PassedStructReader(ISlotDeclaredTypeReader slotTypes, IStructSplitShapes shapes) : IPassedStructReader
{
    // What a call takes by its fields (StructLocalScalarReplacer).
    private const int MostParts = 4;

    private readonly ISlotDeclaredTypeReader _slotTypes = slotTypes ?? throw new ArgumentNullException(nameof(slotTypes));
    private readonly IStructSplitShapes _shapes = shapes ?? throw new ArgumentNullException(nameof(shapes));

    public CliTypeIdentity? Read(CilMethodBody body, CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(body);
        return instruction is { Operation: CilOperation.LoadLocal or CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var index } } &&
            _slotTypes.Read(body, (instruction.Operation == CilOperation.LoadArgument, index)) is { StackKind: CliValueKind.ValueType } type &&
            _shapes.Shape(type) is { DeclaredSize: false, Leaves: <= MostParts }
            ? type
            : null;
    }
}
