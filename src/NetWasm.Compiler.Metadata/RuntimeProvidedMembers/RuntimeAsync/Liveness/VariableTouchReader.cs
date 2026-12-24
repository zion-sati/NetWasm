// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;

// An instruction's own load or store, then a write and a read through an address it consumes.
internal sealed class VariableTouchReader : IVariableTouchReader
{
    public VariableTouches Read(CilMethodBody body, CilAddressUses addresses)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(addresses);
        var instructions = body.Instructions;
        var locals = body.Locals.Length;
        var touches = new List<VariableTouch>?[instructions.Length];
        for (var position = 0; position < instructions.Length; position++)
        {
            var at = position;
            switch (instructions[position])
            {
                case { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index local }:
                    Touch(local.Value, reads: false);
                    break;
                case { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index local }:
                    Touch(local.Value, reads: true);
                    break;
                case { Operation: CilOperation.StoreArgument, Operand: CilOperand.Index argument }:
                    Touch(locals + argument.Value, reads: false);
                    break;
                case { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index argument }:
                    Touch(locals + argument.Value, reads: true);
                    break;
            }
            if (addresses.Writes(position, out var written)) Touch(written.Local ? written.Index : locals + written.Index, reads: false);
            if (addresses.Reads(position, out var read)) Touch(read.Local ? read.Index : locals + read.Index, reads: true);

            void Touch(int variable, bool reads) => (touches[at] ??= []).Add(new(variable, reads));
        }
        return new(touches);
    }
}
