// Portions derived from dotnet/runtime System.Linq.Expressions at commit
// deae2e32bf0e018e09d64597b7c59b62b73bb3ce.
// Licensed to the .NET Foundation under one or more agreements. The .NET
// Foundation licenses this file to you under the MIT license.
// NetWasm adaptation: the interpreter's boxes hold any object, so setting a variable checks the value against the
// variable's type, as compiled code's StrongBox<T> does.

using System.Runtime.CompilerServices;

namespace System.Linq.Expressions.Interpreter
{
    internal sealed class RuntimeVariables(StrongBox<object?>[] boxes, CastInstruction[] casts) : IRuntimeVariables
    {
        int IRuntimeVariables.Count => boxes.Length;

        object? IRuntimeVariables.this[int index]
        {
            // A struct variable changes in its box, so it is copied out and in.
            get => RuntimeHelpers.GetObjectValue(boxes[index].Value);
            set => boxes[index].Value = RuntimeHelpers.GetObjectValue(casts[index].Cast(value));
        }
    }

    // The boxes on the stack, in the order the node names the variables, as an IRuntimeVariables.
    internal sealed class NewRuntimeVariablesInstruction(CastInstruction[] casts) : Instruction
    {
        internal override int ConsumedStack => casts.Length;

        internal override int ProducedStack => 1;

        internal override int Run(InterpretedFrame frame)
        {
            var boxes = new StrongBox<object?>[casts.Length];
            for (var index = boxes.Length - 1; index >= 0; index--)
            {
                boxes[index] = (StrongBox<object?>)frame.Pop()!;
            }
            frame.Push(new RuntimeVariables(boxes, casts));
            return 1;
        }
    }
}
