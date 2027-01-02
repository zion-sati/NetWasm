// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Audit;

// A call of CoreLib's ValueSetAudit.Check goes in front of each return, where branches to it land.
internal sealed class AuditReturnChecker(IAuditMethodFinder checks) : IAuditReturnChecker
{
    private readonly IAuditMethodFinder _checks = checks ?? throw new ArgumentNullException(nameof(checks));

    public CilMethodBody Check(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var check = new CilOperand.MethodInstance(_checks.Find());
        List<CilInstruction>[] replacements =
        [
            .. body.Instructions.Select(instruction => instruction.Operation == CilOperation.Return
                ? new List<CilInstruction> { instruction with { Operation = CilOperation.Call, Operand = check }, instruction }
                : [instruction]),
        ];
        return RenumberedInstructions.Splice(body, replacements);
    }
}
