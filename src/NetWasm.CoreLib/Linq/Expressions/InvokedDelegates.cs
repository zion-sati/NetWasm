// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Reflection;
using System.Runtime.CompilerServices;

namespace System.Linq.Expressions
{
    // The Invoke methods of the delegate types whose values the program's trees invoke, as in `x => f(x)` and
    // `x => f.Invoke(x)`. Upstream's factory finds Invoke by reflection. C# builds the first as Expression.Invoke of a node
    // whose delegate type the compiler reads, and calls Invoke<TDelegate> here in its place; it builds the second with the
    // token of TDelegate's Invoke, which becomes a call of Method<TDelegate>.
    internal static class InvokedDelegates
    {
        private static DelegateInvokeMethod? s_declared;

        internal static InvocationExpression Invoke<TDelegate>(Expression expression, Expression[]? arguments)
        {
            Method<TDelegate>();
            return Expression.Invoke(expression, arguments);
        }

        internal static MethodInfo Method<TDelegate>() =>
            Find(typeof(TDelegate)) ?? (s_declared = new DelegateInvokeMethod(
                typeof(TDelegate), DelegateMetadata.GetInvokeMethod<TDelegate>(), Run<TDelegate>, s_declared));

        // The delegate type's Invoke, or null when no tree the compiler has seen invokes a value of the type.
        internal static MethodInfo? Find(Type delegateType)
        {
            for (var method = s_declared; method is not null; method = method.Next)
            {
                if (method.DeclaringType == delegateType)
                {
                    return method;
                }
            }
            return null;
        }

        // Runs the delegate: the compiler writes the body, a call of TDelegate's Invoke, in place of the call here.
        private static object? Run<TDelegate>(object? target, object?[]? arguments) => RunInvoke<TDelegate>(target, arguments);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern object? RunInvoke<TDelegate>(object? target, object?[]? arguments);

        // What RunInvoke becomes for a delegate type whose arguments or result an array of objects can't hold.
        private static object? RunUnsupported<TDelegate>(object? target, object?[]? arguments) =>
            throw new PlatformNotSupportedException(
                "An expression tree can't invoke a delegate that has a parameter or a result passed by reference, a pointer or a ref struct.");
    }

    // A delegate type's Invoke, which the interpreter runs through InvokedDelegates.Run.
    internal sealed class DelegateInvokeMethod(
        Type delegateType, MethodInfo invoke, Func<object?, object?[]?, object?> run, DelegateInvokeMethod? next) : SelfRunningMethod
    {
        private readonly Type _delegateType = delegateType;
        private readonly MethodInfo _invoke = invoke;
        private readonly Func<object?, object?[]?, object?> _run = run;

        internal DelegateInvokeMethod? Next { get; } = next;

        public override string Name => "Invoke";

        public override Type DeclaringType => _delegateType;

        public override Type ReflectedType => _delegateType;

        public override Type ReturnType => _invoke.ReturnType;

        public override MethodAttributes Attributes =>
            MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.HideBySig | MethodAttributes.NewSlot;

        public override CallingConventions CallingConvention => CallingConventions.Standard | CallingConventions.HasThis;

        public override ParameterInfo[] GetParameters() => _invoke.GetParameters();

        public override string ToString() => _invoke.ToString()!;

        internal override object? Run(object? receiver, object?[]? arguments) => _run(receiver, arguments);
    }
}
