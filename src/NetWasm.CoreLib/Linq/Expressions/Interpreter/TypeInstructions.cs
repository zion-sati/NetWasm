// Portions derived from dotnet/runtime System.Linq.Expressions at commit
// deae2e32bf0e018e09d64597b7c59b62b73bb3ce.
// Licensed to the .NET Foundation under one or more agreements. The .NET
// Foundation licenses this file to you under the MIT license.
// NetWasm adaptation: type tests and checked conversions run on the runtime type table. The interpreter holds a
// nullable as null or its boxed underlying value, so a test against Nullable<T> tests against T.

namespace System.Linq.Expressions.Interpreter
{
    // TypeIs: the value is not null and its type is assignable to the operand type.
    internal sealed class TypeIsInstruction(Type type) : Instruction
    {
        private readonly Type _type = Nullable.GetUnderlyingType(type) ?? type;

        internal override int ConsumedStack => 1;

        internal override int ProducedStack => 1;

        internal override int Run(InterpretedFrame frame)
        {
            frame.Push(_type.IsInstanceOfType(frame.Pop()));
            return 1;
        }
    }

    // TypeEqual: the value is not null and its exact type is the operand type.
    internal sealed class TypeEqualInstruction(Type type) : Instruction
    {
        private readonly Type _type = Nullable.GetUnderlyingType(type) ?? type;

        internal override int ConsumedStack => 1;

        internal override int ProducedStack => 1;

        internal override int Run(InterpretedFrame frame)
        {
            var value = frame.Pop();
            frame.Push(value is not null && value.GetType() == _type);
            return 1;
        }
    }

    // TypeAs: the value when it is an instance of the type, otherwise null.
    internal sealed class TypeAsInstruction(Type type) : Instruction
    {
        private readonly Type _type = Nullable.GetUnderlyingType(type) ?? type;

        internal override int ConsumedStack => 1;

        internal override int ProducedStack => 1;

        internal override int Run(InterpretedFrame frame)
        {
            var value = frame.Pop();
            frame.Push(_type.IsInstanceOfType(value) ? value : null);
            return 1;
        }
    }

    // A downcast, an interface cast or an unboxing conversion, checked as the CLR checks castclass and unbox.any:
    // null passes to a reference or nullable type and throws NullReferenceException for a non-nullable value type;
    // an enum unboxes as its underlying type, and either as any enum of that type; a value of another type throws
    // InvalidCastException.
    internal sealed class CastInstruction(Type type) : Instruction
    {
        private readonly Type _target = Nullable.GetUnderlyingType(type) ?? type;
        private readonly bool _acceptsNull = !type.IsValueType || type.IsNullable;

        // The type code an enum and its underlying type share, or Empty for a target that unboxes from no other type.
        private readonly TypeCode _unboxedCode = !type.IsValueType || type.IsNullable ? TypeCode.Empty : Type.GetTypeCode(type);

        internal override int ConsumedStack => 1;

        internal override int ProducedStack => 1;

        internal override int Run(InterpretedFrame frame)
        {
            frame.Push(Cast(frame.Pop()));
            return 1;
        }

        internal object? Cast(object? value)
        {
            if (value is null)
            {
                return _acceptsNull ? null : throw new NullReferenceException();
            }
            if (_target.IsInstanceOfType(value))
            {
                return value;
            }
            // A value of the target's type code and another type is an enum, or the underlying value of one.
            if (Type.GetTypeCode(value.GetType()) == _unboxedCode)
            {
                if (_target.IsEnum)
                {
                    return Enum.ToObject(_target, value);
                }
                switch (_unboxedCode)
                {
                    case TypeCode.SByte: return (sbyte)value;
                    case TypeCode.Byte: return (byte)value;
                    case TypeCode.Int16: return (short)value;
                    case TypeCode.UInt16: return (ushort)value;
                    case TypeCode.Int32: return (int)value;
                    case TypeCode.UInt32: return (uint)value;
                    case TypeCode.Int64: return (long)value;
                    case TypeCode.UInt64: return (ulong)value;
                }
            }
            throw new InvalidCastException(
                "Unable to cast object of type '" + value.GetType().ToString() + "' to type '" + _target.ToString() + "'.");
        }
    }

    // A number, already converted to the enum's underlying type, or a value of another enum of it, as the enum; a null
    // nullable stays null.
    internal sealed class CastToEnumInstruction(Type type) : Instruction
    {
        internal override int ConsumedStack => 1;

        internal override int ProducedStack => 1;

        internal override int Run(InterpretedFrame frame)
        {
            var value = frame.Pop();
            frame.Push(value is null ? null : Enum.ToObject(type, value));
            return 1;
        }
    }
}
