// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.ControlFlow.Structured.Targets;

internal sealed class StructuredTransferEndValidator : IStructuredTransferEndValidator
{
    // Control leaving a labeled loop's end would leave the loop, so every
    // path through its body ends in a transfer.
    public void Validate(StructuredSequence sequence, StructuredMethod method)
    {
        if (!EndsInTransfer(sequence, method))
            throw new InvalidOperationException("A labeled structured body can reach its end.");
    }

    // Whether every path out of the sequence's end transfers: its last region transfers, or is an if both of whose
    // arms end in a transfer, or a conditional loop whose exit body does and that no break leaves. The sequences
    // that must all end in a transfer wait in a heap stack.
    private static bool EndsInTransfer(StructuredSequence sequence, StructuredMethod method)
    {
        var pending = new Stack<StructuredSequence>();
        pending.Push(sequence);
        while (pending.TryPop(out var current))
        {
            if (current.Regions.IsEmpty)
            {
                return false;
            }

            switch (current.Regions[^1])
            {
                case StructuredLabelBranch or StructuredLoopBreak or StructuredLoopContinue or
                    StructuredDispatcherContinue or StructuredLabeledLoop or StructuredSwitch:
                    break;
                case StructuredCode code when method.Blocks[code.Occurrence.Block].Exit is StructuredTerminalExit:
                    break;
                case StructuredIf conditional:
                    pending.Push(conditional.WhenTrue);
                    pending.Push(conditional.WhenFalse);
                    break;
                // A break would leave it at its end; labeled structure has none.
                case StructuredLoop { Condition: not null } loop
                    when !ContainsBreak(loop.Body) && !ContainsBreak(loop.ContinueBody):
                    pending.Push(loop.ExitBody);
                    break;
                default:
                    return false;
            }
        }

        return true;
    }

    // Whether a break in the sequence leaves its loop: one in its code, its ifs' arms or its labeled bodies, but not
    // in a nested loop, which it would leave instead. The sequences to search wait in a heap stack.
    private static bool ContainsBreak(StructuredSequence sequence)
    {
        var pending = new Stack<StructuredSequence>();
        pending.Push(sequence);
        while (pending.TryPop(out var current))
        {
            foreach (var region in current.Regions)
            {
                switch (region)
                {
                    case StructuredLoopBreak:
                        return true;
                    case StructuredIf conditional:
                        pending.Push(conditional.WhenTrue);
                        pending.Push(conditional.WhenFalse);
                        break;
                    case StructuredLabeledBlock labeled:
                        pending.Push(labeled.Body);
                        break;
                    case StructuredLabeledLoop labeled:
                        pending.Push(labeled.Body);
                        break;
                }
            }
        }

        return false;
    }
}
