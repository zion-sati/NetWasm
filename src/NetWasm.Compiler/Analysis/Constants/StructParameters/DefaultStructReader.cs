// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.StructParameters;

// default(T), as Roslyn writes it, is a local initialized to default and loaded. Where the struct's fields were made locals of
// their own, a call that takes the struct whole has it put together again first: initialized, then given each field. One given
// only zeros and nulls is as default.
internal sealed class DefaultStructReader : IDefaultStructReader
{
    public bool Pushes(ImmutableArray<CilInstruction> block, int position, IReadOnlyDictionary<int, ScalarConstant> locals)
    {
        ArgumentNullException.ThrowIfNull(locals);
        if (block[position] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var loaded } }) return false;
        var sequence = new InstructionSequence(block);
        var last = sequence.Previous(position);
        while (last >= 0 && block[last].Operation == CilOperation.StoreField)
        {
            var value = sequence.Previous(last);
            if (value < 0 || !IsZero(block[value], locals)) return false;
            var field = sequence.Previous(value);
            if (field < 0 || !Addresses(block[field], loaded)) return false;
            last = sequence.Previous(field);
        }
        return last >= 0 &&
            block[last] is
            {
                Operation: CilOperation.InitializeObject,
                Operand: CilOperand.TypeIdentity { Value: { StackKind: CliValueKind.ValueType, ContainsGenericParameters: false } },
            } &&
            sequence.Previous(last) is >= 0 and var address && Addresses(block[address], loaded);
    }

    private static bool Addresses(CilInstruction instruction, int local) =>
        instruction is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var addressed } } && addressed == local;

    private static bool IsZero(CilInstruction instruction, IReadOnlyDictionary<int, ScalarConstant> locals) =>
        ZeroConstants.Loads(instruction) ||
        instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } &&
        locals.GetValueOrDefault(local) is ScalarConstant.Null or ScalarConstant.Int32 { Value: 0 };
}
