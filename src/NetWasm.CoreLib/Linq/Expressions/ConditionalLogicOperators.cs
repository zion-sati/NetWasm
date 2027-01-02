// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Reflection;
using System.Runtime.CompilerServices;

namespace System.Linq.Expressions
{
    // The true and false operators of the types whose && and || the program's trees use, which upstream's factories find by
    // name through reflection. C# builds `a && b` of such a type as Expression.AndAlso with the type's & operator; the
    // compiler makes it a call of AndAlso<TDeclaring> here, TDeclaring being the type that declares the operator.
    internal sealed class ConditionalLogicOperators
    {
        private static ConditionalLogicOperators? s_declared;

        private readonly Type _declaringType;
        private readonly MethodInfo _true;
        private readonly MethodInfo _false;
        private readonly ConditionalLogicOperators? _next;

        private ConditionalLogicOperators(Type declaringType, MethodInfo @true, MethodInfo @false, ConditionalLogicOperators? next)
        {
            _declaringType = declaringType;
            _true = @true;
            _false = @false;
            _next = next;
        }

        internal static BinaryExpression AndAlso<TDeclaring>(Expression left, Expression right, MethodInfo method)
        {
            Declare<TDeclaring>();
            return Expression.AndAlso(left, right, method);
        }

        internal static BinaryExpression OrElse<TDeclaring>(Expression left, Expression right, MethodInfo method)
        {
            Declare<TDeclaring>();
            return Expression.OrElse(left, right, method);
        }

        // The type's true or false operator, or null when no tree the compiler has seen uses its && or ||.
        internal static MethodInfo? Find(Type declaringType, bool isTrue)
        {
            for (var operators = s_declared; operators is not null; operators = operators._next)
            {
                if (operators._declaringType == declaringType)
                {
                    return isTrue ? operators._true : operators._false;
                }
            }
            return null;
        }

        private static void Declare<TDeclaring>()
        {
            var type = typeof(TDeclaring);
            if (Find(type, isTrue: true) is null)
            {
                s_declared = new(type, Method(TrueOperatorHandle<TDeclaring>(), type), Method(FalseOperatorHandle<TDeclaring>(), type), s_declared);
            }
        }

        private static MethodInfo Method(RuntimeMethodHandle handle, Type declaringType) =>
            (MethodInfo)MethodBase.GetMethodFromHandle(handle, declaringType.TypeHandle)!;

        // The compiler replaces these with the tokens of the type's op_True and op_False.
        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern RuntimeMethodHandle TrueOperatorHandle<TDeclaring>();

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern RuntimeMethodHandle FalseOperatorHandle<TDeclaring>();
    }
}
