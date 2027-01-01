// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Leaves out the nops that earlier rewrites put in place of what they removed, for a rule that reads instructions in a row.
// A branch to one goes to the next instruction that stays.
internal sealed class NopDropper : IMethodRewriteRule
{
    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return body.Instructions.Any(static instruction => instruction.Operation == CilOperation.Nop)
            ? RenumberedInstructions.Splice(body,
                [.. body.Instructions.Select(static instruction => instruction.Operation == CilOperation.Nop
                    ? new List<CilInstruction>()
                    : [instruction])])
            : body;
    }
}
