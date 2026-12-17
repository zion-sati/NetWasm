// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structured;

// The walk over every block occurrence in structured code, in reading order and without recursion: a code region's
// block, a switch's head then its chain, a conditional's or loop's condition before its bodies, a post-test loop's
// after its body, and a dispatcher's blocks before its exits. An exception region is handed to VisitExceptionRegion,
// which may schedule its group's code.
public abstract class StructuredOccurrenceWalker<TContext> : StructuredSequenceWalker<TContext>
{
    protected abstract void VisitOccurrence(StructuredBlockOccurrence occurrence, TContext context);

    protected virtual void VisitExceptionRegion(StructuredExceptionRegion region, TContext context)
    {
    }

    protected override void VisitLeaf(StructuredRegion region, TContext context)
    {
        switch (region)
        {
            case StructuredCode code:
                VisitOccurrence(code.Occurrence, context);
                break;
            case StructuredSwitch table:
                VisitOccurrence(table.Head, context);
                foreach (var block in table.Chain)
                {
                    VisitOccurrence(block, context);
                }
                break;
            case StructuredExceptionRegion exception:
                VisitExceptionRegion(exception, context);
                break;
        }
    }

    protected override void Enter(StructuredRegion region, TContext context)
    {
        switch (region)
        {
            case StructuredIf conditional:
                VisitOccurrence(conditional.Condition, context);
                break;
            case StructuredLoop { Condition: { } condition }:
                VisitOccurrence(condition, context);
                break;
            case StructuredDispatcher dispatcher:
                foreach (var block in dispatcher.Blocks)
                {
                    VisitOccurrence(block.Occurrence, context);
                }
                break;
        }
    }

    protected override TContext EnterBody(StructuredRegion region, int index, TContext context)
    {
        if (region is StructuredPostTestLoop loop && index == 1)
        {
            VisitOccurrence(loop.Condition, context);
        }

        return context;
    }
}
