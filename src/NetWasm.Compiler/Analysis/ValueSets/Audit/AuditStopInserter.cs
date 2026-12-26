// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Audit;

// A call of CoreLib's ValueSetAudit.Fail goes in front of the stop's first instruction, where branches to it land. The code
// after it stays, so an audited program holds what the program without the audit does.
internal sealed class AuditStopInserter(IAuditMethodFinder failures) : IAuditStopInserter
{
    private readonly IAuditMethodFinder _failures = failures ?? throw new ArgumentNullException(nameof(failures));

    public CilMethodBody Insert(CilMethodBody body, ImmutableArray<AuditStop> stops)
    {
        ArgumentNullException.ThrowIfNull(body);
        var messages = stops.ToDictionary(static stop => stop.Offset, static stop => stop.Message);
        var fail = new CilOperand.MethodInstance(_failures.Find());
        List<CilInstruction>[] replacements =
        [
            .. body.Instructions.Select(instruction => messages.TryGetValue(instruction.Offset, out var message)
                ? new List<CilInstruction>
                {
                    instruction with { Operation = CilOperation.LoadString, Operand = new CilOperand.UserString(message) },
                    instruction with { Operation = CilOperation.Call, Operand = fail },
                    instruction,
                }
                : [instruction]),
        ];
        return RenumberedInstructions.Splice(body, replacements) with { MaxStack = body.MaxStack + 1 };
    }
}
