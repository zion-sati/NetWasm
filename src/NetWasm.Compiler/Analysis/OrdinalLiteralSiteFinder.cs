// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class OrdinalLiteralSiteFinder : IOrdinalLiteralSiteFinder
{
    // StringComparison.Ordinal.
    private const int Ordinal = 4;

    public OrdinalLiteralSite? Find(ImmutableArray<CilInstruction> instructions, int call, OrdinalLiteralCallForm form)
    {
        var at = call - 1;
        if (form.Ordinal)
        {
            if (instructions[at] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: Ordinal } })
            {
                return null;
            }
            at--;
        }
        if (at < 1)
        {
            return null;
        }
        if (IsLiteral(instructions[at]))
        {
            // Two literals stay for constant folding.
            return IsConstant(instructions[at - 1]) ? null : new(at, form.Right, true);
        }
        return form.Left is { } left && instructions[at].Operation is CilOperation.LoadArgument or CilOperation.LoadLocal &&
            IsLiteral(instructions[at - 1])
            ? new(at - 1, left, false)
            : null;
    }

    private static bool IsLiteral(CilInstruction instruction) =>
        instruction is
        {
            Operation: CilOperation.LoadString,
            Operand: CilOperand.UserString { Value.Length: <= OrdinalLiteralArguments.MaximumLength },
        };

    private static bool IsConstant(CilInstruction instruction) =>
        instruction.Operation is CilOperation.LoadString or CilOperation.LoadNull;
}
