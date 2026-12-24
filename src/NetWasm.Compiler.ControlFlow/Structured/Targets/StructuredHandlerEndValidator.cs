// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structured.Targets;

internal sealed class StructuredHandlerEndValidator : IStructuredHandlerEndValidator
{
    // A finally or fault handler is left by falling out of its end: emission writes no branch for endfinally. So an
    // endfinally ends its handler, where falling out of it reaches the handler's end: the last region of the handler,
    // or of an if arm, a loop's exit body or a labeled loop's body that ends it. Falling out of a loop's body or
    // continuation loops back, and out of a labeled block's body reaches the block after it. In a dispatcher and in
    // the continuations of a nested exception region, emission does write that branch, since other code of the handler
    // may follow them. The nested sequences wait in a heap stack, each with whether falling out of it ends the
    // handler.
    public void Validate(StructuredSequence handler, StructuredMethod method)
    {
        var pending = new Stack<(StructuredSequence Sequence, bool Ends)>();
        pending.Push((handler, true));
        while (pending.TryPop(out var current))
        {
            var (sequence, ends) = current;
            for (var index = 0; index < sequence.Regions.Length; index++)
            {
                var last = ends && index == sequence.Regions.Length - 1;
                switch (sequence.Regions[index])
                {
                    case StructuredCode code when !last &&
                        method.Blocks[code.Occurrence.Block].Exit is StructuredTerminalExit
                        {
                            Instruction.Operation: CilOperation.EndFinally,
                        }:
                        throw new InvalidOperationException("An endfinally does not end its handler.");
                    case StructuredIf conditional:
                        pending.Push((conditional.WhenTrue, last));
                        pending.Push((conditional.WhenFalse, last));
                        break;
                    case StructuredLoop loop:
                        pending.Push((loop.Body, false));
                        pending.Push((loop.ContinueBody, false));
                        pending.Push((loop.ExitBody, last));
                        break;
                    case StructuredPostTestLoop loop:
                        pending.Push((loop.Body, false));
                        pending.Push((loop.ContinueBody, false));
                        pending.Push((loop.ExitBody, last));
                        break;
                    case StructuredLabeledBlock block:
                        pending.Push((block.Body, false));
                        break;
                    case StructuredLabeledLoop loop:
                        pending.Push((loop.Body, last));
                        break;
                }
            }
        }
    }
}
