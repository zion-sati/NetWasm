// Portions derived from dotnet/runtime System.Linq.Expressions at commit
// deae2e32bf0e018e09d64597b7c59b62b73bb3ce.
// Licensed to the .NET Foundation under one or more agreements. The .NET
// Foundation licenses this file to you under the MIT license.

namespace System.Linq.Expressions.Interpreter
{
    internal sealed class Interpreter
    {
        private readonly InstructionArray _instructions;
        private readonly int _localCount;
        private readonly bool _returnsValue;

        internal Interpreter(InstructionArray instructions, int localCount, bool returnsValue)
        {
            _instructions = instructions;
            _localCount = localCount;
            _returnsValue = returnsValue;
        }

        // Runs instructions within the given frame. An exception an instruction throws leaves through the instruction
        // of the try it is in, which runs the try's handlers (EnterTryCatchFinallyInstruction).
        internal object? Run(object?[] arguments, System.Runtime.CompilerServices.StrongBox<object?>[]? closure)
        {
            var frame = new InterpretedFrame(_instructions, arguments, _localCount)
            {
                Closure = closure,
            };
            frame.Run(0, _instructions.Instructions.Length);

            // A lambda with a result leaves it on the stack; a void lambda leaves nothing.
            if (frame.StackIndex != _localCount + (_returnsValue ? 1 : 0))
            {
                throw new InvalidOperationException(
                    "The interpreted lambda completed with an invalid stack depth.");
            }
            return _returnsValue ? frame.Pop() : null;
        }
    }
}
