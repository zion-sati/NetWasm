// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// NetWasm addition: the public operator methods of IntPtr and UIntPtr, which upstream's expression factories find by name
// through reflection. C# converts to and from nint and nuint in an expression tree without naming the method.

using System.Reflection;

namespace System.Linq.Expressions
{
    internal enum NativeIntegerOperatorKind
    {
        FromInt32,
        FromInt64,
        ToInt32,
        ToInt64,
        FromUInt32,
        FromUInt64,
        ToUInt32,
        ToUInt64,
        Equal,
        NotEqual,
        Add,
        Subtract,
        EqualUnsigned,
        NotEqualUnsigned,
        AddUnsigned,
        SubtractUnsigned,
    }

    internal static class NativeIntegerOperators
    {
        private static NativeIntegerOperatorMethod?[]? s_methods;

        internal static bool Declares(Type type) => type == typeof(nint) || type == typeof(nuint);

        // The conversion between the two non-nullable types, or null where neither native integer declares one.
        internal static MethodInfo? Conversion(Type from, Type to)
        {
            if (to == typeof(nint))
            {
                return from == typeof(int) ? Method(NativeIntegerOperatorKind.FromInt32)
                    : from == typeof(long) ? Method(NativeIntegerOperatorKind.FromInt64) : null;
            }
            if (from == typeof(nint))
            {
                return to == typeof(int) ? Method(NativeIntegerOperatorKind.ToInt32)
                    : to == typeof(long) ? Method(NativeIntegerOperatorKind.ToInt64) : null;
            }
            if (to == typeof(nuint))
            {
                return from == typeof(uint) ? Method(NativeIntegerOperatorKind.FromUInt32)
                    : from == typeof(ulong) ? Method(NativeIntegerOperatorKind.FromUInt64) : null;
            }
            if (from == typeof(nuint))
            {
                return to == typeof(uint) ? Method(NativeIntegerOperatorKind.ToUInt32)
                    : to == typeof(ulong) ? Method(NativeIntegerOperatorKind.ToUInt64) : null;
            }
            return null;
        }

        // The binary operator a native integer declares under the name for the operand types, or null. Each type is compared
        // where its operators are chosen, so a program that never uses the type keeps none of them.
        internal static MethodInfo? Binary(string name, Type left, Type right)
        {
            if (left == typeof(nint))
            {
                return Binary(name, right == typeof(nint), right,
                    NativeIntegerOperatorKind.Equal, NativeIntegerOperatorKind.NotEqual,
                    NativeIntegerOperatorKind.Add, NativeIntegerOperatorKind.Subtract);
            }
            if (left == typeof(nuint))
            {
                return Binary(name, right == typeof(nuint), right,
                    NativeIntegerOperatorKind.EqualUnsigned, NativeIntegerOperatorKind.NotEqualUnsigned,
                    NativeIntegerOperatorKind.AddUnsigned, NativeIntegerOperatorKind.SubtractUnsigned);
            }
            return null;
        }

        private static MethodInfo? Binary(
            string name, bool isSameType, Type right, NativeIntegerOperatorKind equal, NativeIntegerOperatorKind notEqual,
            NativeIntegerOperatorKind add, NativeIntegerOperatorKind subtract) => name switch
            {
                "op_Equality" when isSameType => Method(equal),
                "op_Inequality" when isSameType => Method(notEqual),
                "op_Addition" when right == typeof(int) => Method(add),
                "op_Subtraction" when right == typeof(int) => Method(subtract),
                _ => null,
            };

        // As the operators of IntPtr and UIntPtr: a conversion that does not fit the target throws an OverflowException.
        internal static object Convert(NativeIntegerOperatorKind kind, object value) => kind switch
        {
            NativeIntegerOperatorKind.FromInt32 => (nint)(int)value,
            NativeIntegerOperatorKind.FromInt64 => checked((nint)(long)value),
            NativeIntegerOperatorKind.ToInt32 => checked((int)(nint)value),
            NativeIntegerOperatorKind.ToInt64 => (long)(nint)value,
            NativeIntegerOperatorKind.FromUInt32 => (nuint)(uint)value,
            NativeIntegerOperatorKind.FromUInt64 => checked((nuint)(ulong)value),
            NativeIntegerOperatorKind.ToUInt32 => checked((uint)(nuint)value),
            NativeIntegerOperatorKind.ToUInt64 => (ulong)(nuint)value,
            _ => throw new InvalidOperationException("The native integer operator is not a conversion."),
        };

        internal static object Apply(NativeIntegerOperatorKind kind, object left, object right) => kind switch
        {
            NativeIntegerOperatorKind.Equal => (nint)left == (nint)right,
            NativeIntegerOperatorKind.NotEqual => (nint)left != (nint)right,
            NativeIntegerOperatorKind.Add => (nint)left + (int)right,
            NativeIntegerOperatorKind.Subtract => (nint)left - (int)right,
            NativeIntegerOperatorKind.EqualUnsigned => (nuint)left == (nuint)right,
            NativeIntegerOperatorKind.NotEqualUnsigned => (nuint)left != (nuint)right,
            NativeIntegerOperatorKind.AddUnsigned => (nuint)left + (nuint)(int)right,
            NativeIntegerOperatorKind.SubtractUnsigned => (nuint)left - (nuint)(int)right,
            _ => throw new InvalidOperationException("The native integer operator is not binary."),
        };

        private static NativeIntegerOperatorMethod Method(NativeIntegerOperatorKind kind)
        {
            var methods = s_methods ??= new NativeIntegerOperatorMethod?[(int)NativeIntegerOperatorKind.SubtractUnsigned + 1];
            return methods[(int)kind] ??= Describe(kind);
        }

        private static NativeIntegerOperatorMethod Describe(NativeIntegerOperatorKind kind)
        {
            return kind switch
            {
                NativeIntegerOperatorKind.FromInt32 => Conversion(typeof(nint), typeof(int), typeof(nint)),
                NativeIntegerOperatorKind.FromInt64 => Conversion(typeof(nint), typeof(long), typeof(nint)),
                NativeIntegerOperatorKind.ToInt32 => Conversion(typeof(nint), typeof(nint), typeof(int)),
                NativeIntegerOperatorKind.ToInt64 => Conversion(typeof(nint), typeof(nint), typeof(long)),
                NativeIntegerOperatorKind.FromUInt32 => Conversion(typeof(nuint), typeof(uint), typeof(nuint)),
                NativeIntegerOperatorKind.FromUInt64 => Conversion(typeof(nuint), typeof(ulong), typeof(nuint)),
                NativeIntegerOperatorKind.ToUInt32 => Conversion(typeof(nuint), typeof(nuint), typeof(uint)),
                NativeIntegerOperatorKind.ToUInt64 => Conversion(typeof(nuint), typeof(nuint), typeof(ulong)),
                NativeIntegerOperatorKind.Equal => Comparison("op_Equality", typeof(nint)),
                NativeIntegerOperatorKind.NotEqual => Comparison("op_Inequality", typeof(nint)),
                NativeIntegerOperatorKind.EqualUnsigned => Comparison("op_Equality", typeof(nuint)),
                NativeIntegerOperatorKind.NotEqualUnsigned => Comparison("op_Inequality", typeof(nuint)),
                NativeIntegerOperatorKind.Add => Offset("op_Addition", typeof(nint)),
                NativeIntegerOperatorKind.Subtract => Offset("op_Subtraction", typeof(nint)),
                NativeIntegerOperatorKind.AddUnsigned => Offset("op_Addition", typeof(nuint)),
                _ => Offset("op_Subtraction", typeof(nuint)),
            };

            NativeIntegerOperatorMethod Conversion(Type owner, Type from, Type to) =>
                new(kind, "op_Explicit", owner, to, (from, "value"));
            NativeIntegerOperatorMethod Comparison(string name, Type owner) =>
                new(kind, name, owner, typeof(bool), (owner, "value1"), (owner, "value2"));
            NativeIntegerOperatorMethod Offset(string name, Type owner) =>
                new(kind, name, owner, owner, (owner, "pointer"), (typeof(int), "offset"));
        }
    }

    internal sealed class NativeIntegerOperatorMethod : DescribedOperatorMethod
    {
        private readonly NativeIntegerOperatorKind _kind;

        internal NativeIntegerOperatorMethod(
            NativeIntegerOperatorKind kind, string name, Type declaringType, Type returnType, params (Type Type, string Name)[] parameters)
            : base(name, declaringType, returnType, parameters) => _kind = kind;

        internal override object? Run(object? receiver, object?[]? arguments) => _kind <= NativeIntegerOperatorKind.ToUInt64
            ? NativeIntegerOperators.Convert(_kind, arguments![0]!)
            : NativeIntegerOperators.Apply(_kind, arguments![0]!, arguments[1]!);
    }
}
