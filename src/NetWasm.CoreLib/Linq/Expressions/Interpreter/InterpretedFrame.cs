// Portions derived from dotnet/runtime System.Linq.Expressions at commit
// deae2e32bf0e018e09d64597b7c59b62b73bb3ce.
// Licensed to the .NET Foundation under one or more agreements. The .NET
// Foundation licenses this file to you under the MIT license.
// NetWasm adaptation: the frames keep no parent chain or debugging trace.

namespace System.Linq.Expressions.Interpreter
{
    internal sealed class InterpretedFrame
    {
        internal static readonly object NoValue = new object();

        private readonly int _localCount;
        private readonly int[]? _continuations;
        private int _pendingContinuation = -1;
        private object? _pendingValue = NoValue;

        internal InterpretedFrame(
            InstructionArray instructions,
            object?[] arguments,
            int localCount)
        {
            if (arguments.Length > localCount)
            {
                throw new InvalidOperationException(
                    "The interpreted frame has fewer locals than arguments.");
            }

            _localCount = localCount;
            Instructions = instructions.Instructions;
            Labels = instructions.Labels;
            Data = new object?[checked(localCount + instructions.MaxStackDepth)];
            for (var index = 0; index < arguments.Length; index++)
            {
                Data[index] = arguments[index];
            }
            StackIndex = localCount;
            if (instructions.MaxContinuationDepth > 0)
            {
                _continuations = new int[instructions.MaxContinuationDepth];
            }
        }

        internal Instruction[] Instructions { get; }

        internal RuntimeLabel[] Labels { get; }

        internal object?[] Data { get; }

        // The boxes of the variables a nested lambda captures from the frames that made it, in its closure's order.
        internal System.Runtime.CompilerServices.StrongBox<object?>[]? Closure { get; init; }

        internal int StackIndex { get; set; }

        internal int InstructionIndex { get; set; }

        // How many finally and fault blocks the frame still has to run.
        internal int ContinuationIndex { get; set; }

        internal void Push(object? value) => Data[StackIndex++] = value;

        internal object? Pop()
        {
            var index = --StackIndex;
            var value = Data[index];
            Data[index] = null;
            return value;
        }

        internal object? Peek() => Data[StackIndex - 1];

        internal void SetStackDepth(int depth) => StackIndex = _localCount + depth;

        // Runs from the current instruction for as long as execution stays in [start, end), and returns the index it
        // left for, which is the current instruction then.
        internal int Run(int start, int end)
        {
            var instructions = Instructions;
            var index = InstructionIndex;
            while (index >= start && index < end)
            {
                index += instructions[index].Run(this);
                InstructionIndex = index;
            }
            return index;
        }

        internal bool IsJumpHappened() => _pendingContinuation >= 0;

        internal void RemoveContinuation() => ContinuationIndex--;

        internal void PushContinuation(int continuation) => _continuations![ContinuationIndex++] = continuation;

        internal int YieldToCurrentContinuation()
        {
            var target = Labels[_continuations![ContinuationIndex - 1]];
            SetStackDepth(target.StackDepth);
            return target.Index - InstructionIndex;
        }

        // Called from LeaveFinallyInstruction.
        internal int YieldToPendingContinuation()
        {
            var pendingTarget = Labels[_pendingContinuation];

            // The current continuation might have higher priority (the continuation index is its depth).
            if (pendingTarget.ContinuationStackDepth < ContinuationIndex)
            {
                return YieldToCurrentContinuation();
            }

            SetStackDepth(pendingTarget.StackDepth);
            if (_pendingValue != NoValue)
            {
                Data[StackIndex - 1] = _pendingValue;
            }

            // The jump got to its target.
            _pendingContinuation = -1;
            _pendingValue = NoValue;
            return pendingTarget.Index - InstructionIndex;
        }

        internal void PushPendingContinuation()
        {
            Push(_pendingContinuation);
            Push(_pendingValue);
            _pendingContinuation = -1;
            _pendingValue = NoValue;
        }

        internal void PopPendingContinuation()
        {
            _pendingValue = Pop();
            _pendingContinuation = (int)Pop()!;
        }

        internal int Goto(int labelIndex, object? value)
        {
            var target = Labels[labelIndex];
            if (ContinuationIndex == target.ContinuationStackDepth)
            {
                SetStackDepth(target.StackDepth);
                if (value != NoValue)
                {
                    Data[StackIndex - 1] = value;
                }
                return target.Index - InstructionIndex;
            }

            // In the middle of another jump, that one's target is forgotten and replaced by this one.
            _pendingContinuation = labelIndex;
            _pendingValue = value;
            return YieldToCurrentContinuation();
        }
    }
}
