// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Reflection;

namespace System.Linq.Expressions
{
    // A method that an expression tree calls and that the compiler has no descriptor of, such as a delegate type's Invoke.
    // It runs itself when the interpreter calls it.
    internal abstract class SelfRunningMethod : MethodInfo
    {
        internal sealed override bool IsExpressionExecutable => true;

        public sealed override MethodInfo GetBaseDefinition() => this;

        internal abstract object? Run(object? receiver, object?[]? arguments);
    }
}
