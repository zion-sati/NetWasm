// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Reflection;
using System.Runtime.CompilerServices;

namespace System.Linq.Expressions
{
    // What a delegate that an expression tree makes of a method group holds as its target: the method, and the object it
    // runs on. Delegate shows and compares that object in its place.
    internal sealed class MethodGroupTarget(MethodInfo method, object? target) : ObjectArrayDelegateTarget
    {
        private readonly MethodInfo _method = method;

        internal object? Target { get; } = target;

        internal override object? InvokeCore(object?[] arguments)
        {
            // An extension method's delegate holds its first argument.
            if (_method.IsStatic && _method.GetParameters().Length > arguments.Length)
            {
                var all = new object?[arguments.Length + 1];
                all[0] = Target;
                Array.Copy(arguments, 0, all, 1, arguments.Length);
                arguments = all;
            }
            return _method is SelfRunningMethod selfRunning
                ? selfRunning.Run(Target, arguments)
                : RuntimeMemberExecution.InvokeMethod(_method, Target, arguments);
        }

        public override bool Equals(object? obj) =>
            obj is MethodGroupTarget other && _method == other._method && ReferenceEquals(Target, other.Target);

        public override int GetHashCode() => _method.GetHashCode() * 13 + RuntimeHelpers.GetHashCode(Target);
    }
}
