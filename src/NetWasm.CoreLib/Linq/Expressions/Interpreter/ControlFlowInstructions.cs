// Portions derived from dotnet/runtime System.Linq.Expressions at commit
// deae2e32bf0e018e09d64597b7c59b62b73bb3ce.
// Licensed to the .NET Foundation under one or more agreements. The .NET
// Foundation licenses this file to you under the MIT license.

namespace System.Linq.Expressions.Interpreter
{
    internal abstract class OffsetInstruction : Instruction
    {
        private const int Unknown = int.MinValue;
        private int _offset = Unknown;

        internal void Fixup(int offset)
        {
            if (_offset != Unknown || offset == Unknown)
            {
                throw new InvalidOperationException(
                    "An interpreted branch has an invalid fixup.");
            }
            _offset = offset;
        }

        protected int Offset => _offset != Unknown
            ? _offset
            : throw new InvalidOperationException(
                "An interpreted branch was executed before fixup.");
    }

    internal abstract class IndexedBranchInstruction(int labelIndex) : Instruction
    {
        protected int LabelIndex { get; } = labelIndex;

        protected RuntimeLabel GetLabel(InterpretedFrame frame) => frame.Labels[LabelIndex];
    }

    internal sealed class ConditionalBranchInstruction(bool condition) : OffsetInstruction
    {
        internal override int ConsumedStack => 1;

        internal override int Run(InterpretedFrame frame) =>
            (bool)frame.Pop()! == condition ? Offset : 1;
    }

    // NetWasm: the null test of a lifted operand, which upstream makes with an Equal and a BranchTrue.
    internal sealed class BranchNullInstruction : OffsetInstruction
    {
        internal override int ConsumedStack => 1;

        internal override int Run(InterpretedFrame frame) =>
            frame.Pop() is null ? Offset : 1;
    }

    // NetWasm: keeps a non-null left operand of a coalesce as the result and branches past the right
    // operand; a null left operand is popped and the right operand is evaluated.
    internal sealed class CoalescingBranchInstruction : OffsetInstruction
    {
        internal override int ConsumedStack => 1;

        internal override int Run(InterpretedFrame frame)
        {
            if (frame.Peek() is not null)
            {
                return Offset;
            }
            frame.Pop();
            return 1;
        }
    }

    internal sealed class BranchInstruction(bool preservesValue) :
        OffsetInstruction
    {
        internal bool PreservesValue { get; } = preservesValue;

        internal override int ConsumedStack => PreservesValue ? 1 : 0;

        internal override int Run(InterpretedFrame frame) => Offset;
    }

    // Branches to a label that a finally block may stand between, which runs first. A goto that leaves an expression
    // drops what the expression had on the stack: the label's depth is the stack's there.
    internal sealed class GotoInstruction(int labelIndex, bool hasResult, bool hasValue, bool labelTargetGetsValue) :
        IndexedBranchInstruction(labelIndex)
    {
        internal override int ConsumedStack => hasValue ? 1 : 0;

        internal override int ProducedStack => hasResult ? 1 : 0;

        internal override int Run(InterpretedFrame frame)
        {
            var value = hasValue ? frame.Pop() : InterpretedFrame.NoValue;
            return frame.Goto(LabelIndex, labelTargetGetsValue ? value : InterpretedFrame.NoValue);
        }
    }

    // A try with catch handlers, a finally block, or both. It runs its body, its handlers and its finally block within a
    // C# try of the same shape, so that filters run before the finally blocks inside the try do.
    internal sealed class EnterTryCatchFinallyInstruction(int finallyLabelIndex, bool hasFinally) :
        IndexedBranchInstruction(finallyLabelIndex)
    {
        private TryCatchFinallyHandler? _tryHandler;

        internal void SetTryHandler(TryCatchFinallyHandler tryHandler) => _tryHandler = tryHandler;

        internal override int Run(InterpretedFrame frame)
        {
            var tryHandler = _tryHandler!;
            if (hasFinally)
            {
                // The finally block runs before the next goto out of the try gets to its target.
                frame.PushContinuation(LabelIndex);
            }
            var tryIndex = frame.InstructionIndex;
            frame.InstructionIndex++;
            try
            {
                RunBlock(frame, tryHandler, tryHandler.TryStartIndex, tryHandler.TryEndIndex);
            }
            catch (Exception exception) when (tryHandler.HasHandler(frame, exception, out var handler, out var handled))
            {
                frame.InstructionIndex += frame.Goto(handler.LabelIndex, handled);
                frame.Data[handler.ExceptionLocal] = exception;
                RunBlock(frame, tryHandler, handler.HandlerStartIndex, handler.HandlerEndIndex);
            }
            finally
            {
                if (tryHandler.IsFinallyBlockExist)
                {
                    frame.InstructionIndex = tryHandler.FinallyStartIndex;
                    frame.Run(tryHandler.FinallyStartIndex, tryHandler.FinallyEndIndex);
                }
            }
            return frame.InstructionIndex - tryIndex;
        }

        // The body or a handler, then, when it ends normally, the goto that leaves the try.
        private static void RunBlock(InterpretedFrame frame, TryCatchFinallyHandler tryHandler, int start, int end)
        {
            if (frame.Run(start, end) == tryHandler.GotoEndTargetIndex)
            {
                frame.InstructionIndex += frame.Instructions[tryHandler.GotoEndTargetIndex].Run(frame);
            }
        }
    }

    // A try with a fault block, which runs when the body throws.
    internal sealed class EnterTryFaultInstruction(int endLabelIndex) : IndexedBranchInstruction(endLabelIndex)
    {
        private TryFaultHandler? _tryHandler;

        internal void SetTryHandler(TryFaultHandler tryHandler) => _tryHandler = tryHandler;

        internal override int Run(InterpretedFrame frame)
        {
            var tryHandler = _tryHandler!;
            frame.PushContinuation(LabelIndex);
            var tryIndex = frame.InstructionIndex;
            frame.InstructionIndex++;
            var ranWithoutFault = false;
            try
            {
                var index = frame.Run(tryHandler.TryStartIndex, tryHandler.TryEndIndex);
                ranWithoutFault = true;
                frame.RemoveContinuation();
                // A jump out of the body goes on from the continuation, the end of the try, to its target; a body that
                // ended normally goes to the end itself.
                if (frame.IsJumpHappened())
                {
                    frame.InstructionIndex += frame.YieldToPendingContinuation();
                }
                else
                {
                    frame.InstructionIndex += frame.Instructions[index].Run(frame);
                }
            }
            finally
            {
                if (!ranWithoutFault)
                {
                    frame.InstructionIndex = tryHandler.FinallyStartIndex;
                    frame.Run(tryHandler.FinallyStartIndex, tryHandler.FinallyEndIndex);
                }
            }
            return frame.InstructionIndex - tryIndex;
        }
    }

    // The first instruction of a finally block.
    internal sealed class EnterFinallyInstruction(int finallyLabelIndex) : IndexedBranchInstruction(finallyLabelIndex)
    {
        internal override int ProducedStack => 2;

        internal override int Run(InterpretedFrame frame)
        {
            // An exception in the try left the stack as it was; a jump set its depth.
            if (!frame.IsJumpHappened())
            {
                frame.SetStackDepth(GetLabel(frame).StackDepth);
            }
            frame.PushPendingContinuation();
            frame.RemoveContinuation();
            return 1;
        }
    }

    // The last instruction of a finally block.
    internal sealed class LeaveFinallyInstruction : Instruction
    {
        internal override int ConsumedStack => 2;

        internal override int Run(InterpretedFrame frame)
        {
            frame.PopPendingContinuation();
            // After an exception the try's instruction goes on throwing it.
            return frame.IsJumpHappened() ? frame.YieldToPendingContinuation() : 1;
        }
    }

    // The first instruction of a fault block.
    internal sealed class EnterFaultInstruction(int faultLabelIndex) : IndexedBranchInstruction(faultLabelIndex)
    {
        internal override int ProducedStack => 2;

        internal override int Run(InterpretedFrame frame)
        {
            frame.SetStackDepth(GetLabel(frame).StackDepth);
            frame.PushPendingContinuation();
            frame.RemoveContinuation();
            return 1;
        }
    }

    // The last instruction of a fault block.
    internal sealed class LeaveFaultInstruction : Instruction
    {
        internal override int ConsumedStack => 2;

        internal override int Run(InterpretedFrame frame)
        {
            frame.PopPendingContinuation();
            return 1;
        }
    }

    // An instruction that only balances the stack while compiling and is not run: a filter starts with the exception on
    // the stack and ends with it above the filter's result, and a handler starts with the exception above what a try
    // with a value has there.
    internal sealed class StackBalanceInstruction(int consumed, int produced) : Instruction
    {
        internal override int ConsumedStack => consumed;

        internal override int ProducedStack => produced;

        internal override int Run(InterpretedFrame frame) => 1;
    }

    // The last instruction of a catch handler, which goes to the goto that leaves the try.
    internal sealed class LeaveExceptionHandlerInstruction(int gotoEndLabelIndex, bool hasValue) :
        IndexedBranchInstruction(gotoEndLabelIndex)
    {
        internal override int ConsumedStack => hasValue ? 1 : 0;

        internal override int ProducedStack => hasValue ? 1 : 0;

        internal override int Run(InterpretedFrame frame) => GetLabel(frame).Index - frame.InstructionIndex;
    }
}
