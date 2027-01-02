// Portions derived from dotnet/runtime System.Linq.Expressions at commit
// deae2e32bf0e018e09d64597b7c59b62b73bb3ce.
// Licensed to the .NET Foundation under one or more agreements. The .NET
// Foundation licenses this file to you under the MIT license.
// NetWasm adaptation: a handler also keeps the exception it takes in a local of its own, which a rethrow throws again,
// where upstream throws a RethrowException that the handler's try instruction turns into a rethrow; a try nested in the
// handler then sees the exception itself.

using System.Runtime.ExceptionServices;

namespace System.Linq.Expressions.Interpreter
{
    internal sealed class ExceptionFilter(int labelIndex, int start, int end)
    {
        internal int LabelIndex { get; } = labelIndex;

        internal int StartIndex { get; } = start;

        internal int EndIndex { get; } = end;
    }

    internal sealed class ExceptionHandler(
        int labelIndex,
        int handlerStartIndex,
        int handlerEndIndex,
        Type exceptionType,
        int exceptionLocal,
        ExceptionFilter? filter)
    {
        internal int LabelIndex { get; } = labelIndex;

        internal int HandlerStartIndex { get; } = handlerStartIndex;

        internal int HandlerEndIndex { get; } = handlerEndIndex;

        internal int ExceptionLocal { get; } = exceptionLocal;

        internal ExceptionFilter? Filter { get; } = filter;

        internal bool Matches(Exception exception) => exceptionType.IsInstanceOfType(exception);
    }

    internal sealed class TryCatchFinallyHandler(
        int tryStart,
        int tryEnd,
        int gotoEndTargetIndex,
        int finallyStart,
        int finallyEnd,
        ExceptionHandler[] handlers)
    {
        // The start of the finally block of a try without one.
        internal const int NoFinally = -1;

        internal int TryStartIndex { get; } = tryStart;

        internal int TryEndIndex { get; } = tryEnd;

        internal int GotoEndTargetIndex { get; } = gotoEndTargetIndex;

        internal int FinallyStartIndex { get; } = finallyStart;

        internal int FinallyEndIndex { get; } = finallyEnd;

        internal bool IsFinallyBlockExist => FinallyStartIndex != NoFinally;

        // The first handler that takes the exception, with the exception its variable starts with, which its filter may
        // have replaced.
        internal bool HasHandler(
            InterpretedFrame frame,
            Exception exception,
            [Diagnostics.CodeAnalysis.NotNullWhen(true)] out ExceptionHandler? handler,
            out object? handled)
        {
            handled = exception;
            foreach (var candidate in handlers)
            {
                if (candidate.Matches(exception) &&
                    (candidate.Filter is null || FilterPasses(frame, ref handled, candidate.Filter)))
                {
                    handler = candidate;
                    return true;
                }
            }
            handler = null;
            return false;
        }

        // The filter runs before the finally blocks between the throw and its try do. It starts from the stack depth and the
        // continuations its try has: nothing reads what the throwing expression left on the stack above them, and
        // the finally blocks still to run get their continuations back.
        private static bool FilterPasses(InterpretedFrame frame, ref object? exception, ExceptionFilter filter)
        {
            var stackIndex = frame.StackIndex;
            var frameIndex = frame.InstructionIndex;
            var continuationIndex = frame.ContinuationIndex;
            try
            {
                var label = frame.Labels[filter.LabelIndex];
                frame.InstructionIndex = label.Index;
                frame.SetStackDepth(label.StackDepth - 1);
                frame.ContinuationIndex = label.ContinuationStackDepth;
                frame.Push(exception);
                frame.Run(filter.StartIndex, filter.EndIndex);

                // The exception is stored in a local at the start of the filter and loaded from it at the end, so it is
                // now on the top of the stack. It may have been assigned to in the course of the filter running. That
                // change is visible to the handler only when the filter passes.
                var exceptionLocal = frame.Pop();
                if ((bool)frame.Pop()!)
                {
                    exception = exceptionLocal;
                    return true;
                }
            }
            catch
            {
                // Silently eating exceptions and returning false matches the CLR behavior.
            }
            finally
            {
                frame.ContinuationIndex = continuationIndex;
            }

            frame.StackIndex = stackIndex;
            frame.InstructionIndex = frameIndex;
            return false;
        }
    }

    internal sealed class TryFaultHandler(int tryStart, int tryEnd, int finallyStart, int finallyEnd)
    {
        internal int TryStartIndex { get; } = tryStart;

        internal int TryEndIndex { get; } = tryEnd;

        internal int FinallyStartIndex { get; } = finallyStart;

        internal int FinallyEndIndex { get; } = finallyEnd;
    }

    // Rethrow: the exception the enclosing catch took, with its original stack.
    internal sealed class RethrowInstruction(int exceptionLocal) : Instruction
    {
        internal override int Run(InterpretedFrame frame)
        {
            ExceptionDispatchInfo.Capture((Exception)frame.Data[exceptionLocal]!).Throw();
            return 1;
        }
    }
}
