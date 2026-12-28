// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Reflection;
using System.Runtime.CompilerServices;

namespace System.Linq.Expressions
{
    // A method group turned into a delegate, as in `x => list.Select(Parse)`. C# builds it as a call of
    // MethodInfo.CreateDelegate(typeof(TDelegate), target) on the method, which upstream runs by reflection. The compiler
    // reads TDelegate and calls CreateDelegate<TDelegate> here in place of the token of MethodInfo.CreateDelegate.
    internal static class MethodGroups
    {
        internal static MethodInfo CreateDelegate<TDelegate>() => new CreateDelegateMethod(
            static target => ObjectArrayDelegateAdapter.Create<TDelegate>(target)!);
    }

    // MethodInfo.CreateDelegate(Type, object) for one delegate type.
    internal sealed class CreateDelegateMethod(Func<ObjectArrayDelegateTarget, object> create) : SelfRunningMethod
    {
        // The method this describes, named by the token C# builds this lambda with.
        private static readonly MethodInfo s_method = ((MethodCallExpression)
            ((Expression<Func<MethodInfo, Type, object?, Delegate>>)((method, type, target) => method.CreateDelegate(type, target))).Body).Method;

        private readonly Func<ObjectArrayDelegateTarget, object> _create = create;

        public override string Name => "CreateDelegate";

        public override Type DeclaringType => typeof(MethodInfo);

        public override Type ReflectedType => typeof(MethodInfo);

        public override Type ReturnType => typeof(Delegate);

        public override MethodAttributes Attributes =>
            MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.HideBySig | MethodAttributes.NewSlot;

        public override CallingConventions CallingConvention => CallingConventions.Standard | CallingConventions.HasThis;

        public override ParameterInfo[] GetParameters() => s_method.GetParameters();

        public override bool Equals(object? obj) => obj is CreateDelegateMethod;

        public override int GetHashCode() => s_method.GetHashCode();

        public override string ToString() => s_method.ToString()!;

        internal override object? Run(object? receiver, object?[]? arguments)
        {
            var method = (MethodInfo)receiver!;
            if (!method.IsExpressionExecutable)
            {
                throw new PlatformNotSupportedException(
                    "An expression tree can't make a delegate of this method: the compiler has no call of it that takes its arguments from an array.");
            }
            var target = arguments![1];
            if (target is null && !method.IsStatic)
            {
                // .NET runs the method with a null `this`, which member execution refuses.
                throw new PlatformNotSupportedException("An expression tree can't make a delegate that calls an instance method on null.");
            }
            return _create(new MethodGroupTarget(method, target));
        }
    }
}
