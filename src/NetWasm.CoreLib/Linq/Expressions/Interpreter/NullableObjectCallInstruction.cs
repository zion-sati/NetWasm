// Portions derived from dotnet/runtime System.Linq.Expressions at commit
// deae2e32bf0e018e09d64597b7c59b62b73bb3ce.
// Licensed to the .NET Foundation under one or more agreements. The .NET
// Foundation licenses this file to you under the MIT license.
// NetWasm adaptation: Nullable<T>'s own members run as calls of its methods, which the compiler makes from the null or
// the value's box a nullable is held as. This runs the members C# takes from Object.

using System.Reflection;

namespace System.Linq.Expressions.Interpreter
{
    // Equals, GetHashCode, ToString or GetType, as Object declares it, of the nullable on the stack: the call on its value's
    // box, or what a nullable without a value answers. GetType throws for that one, as on any null.
    internal sealed class NullableObjectCallInstruction(MethodInfo method, CallInstruction call) : Instruction
    {
        internal override int ConsumedStack => call.ConsumedStack;

        internal override int ProducedStack => 1;

        internal override int Run(InterpretedFrame frame)
        {
            // Told apart by their result, as naming a method keeps every method's name in the program.
            var result = method.ReturnType;
            if (frame.Data[frame.StackIndex - call.ConsumedStack] is not null || result == typeof(Type))
            {
                return call.Run(frame);
            }
            object? answer = "";
            if (result == typeof(bool))
            {
                // Equals: a null equals a null.
                answer = frame.Pop() is null;
            }
            else if (result == typeof(int))
            {
                answer = 0;
            }
            frame.Pop();
            frame.Push(answer);
            return 1;
        }
    }
}
