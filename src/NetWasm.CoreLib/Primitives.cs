// Primitive contracts and algorithms in this file are adapted from the
// corresponding dotnet/runtime System.Private.CoreLib primitive sources.
// The upstream implementation is licensed under MIT.
// Copyright (c) .NET Foundation and Contributors.
//
// NetWasm retains the supported observable contracts while omitting generic
// math, globalization/provider, UTF-8/span formatting and runtime-only hooks.
using System.Buffers.Binary;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace System
{
    [Serializable]
    [System.Runtime.CompilerServices.TypeForwardedFrom("mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089")]
    public abstract class ValueType
    {
        [MethodImpl(MethodImplOptions.InternalCall)]
        public override extern bool Equals(object? value);

        [MethodImpl(MethodImplOptions.InternalCall)]
        public override extern int GetHashCode();

        public override string ToString() => GetType().ToString();
    }

    [Serializable]
    [System.Runtime.CompilerServices.TypeForwardedFrom("mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089")]
    public abstract class Enum : ValueType, IComparable, IConvertible, IFormattable, ISpanFormattable
    {
        // Enum storage is not an object graph in NetWasm. These narrow calls
        // are the managed/runtime boundary for the operations that need the
        // enum descriptor (underlying type, constants and names). The public
        // methods retain the normal BCL validation and overload surface while
        // the compiler supplies the storage and metadata operation.
        [Intrinsic]
        public override bool Equals(object? value) => InternalEquals(this, value);
        public override int GetHashCode() => InternalGetHashCode(this);
        public int CompareTo(object? value) => InternalCompareTo(this, value);

        public TypeCode GetTypeCode() => InternalGetTypeCode(this);

        [Intrinsic]
        public bool HasFlag(Enum flag)
        {
            if (flag == null)
            {
                throw new ArgumentNullException();
            }
            return InternalHasFlag(this, flag);
        }

        public override string ToString() => InternalToString(this, null, null);

        public string ToString(string? format) => InternalToString(this, format, null);

        public string ToString(IFormatProvider? provider) => InternalToString(this, null, provider);

        public string ToString(string? format, IFormatProvider? provider) =>
            InternalToString(this, format, provider);

        // Upstream's internal entry for formatting a value whose enum type a
        // generic caller does not constrain, such as an interpolated string
        // handler; NetWasm formats it as the enum's ISpanFormattable does.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool TryFormatUnconstrained<TEnum>(
            TEnum value,
            Span<char> destination,
            out int charsWritten,
            [System.Diagnostics.CodeAnalysis.StringSyntax(System.Diagnostics.CodeAnalysis.StringSyntaxAttribute.EnumFormat)] ReadOnlySpan<char> format = default) =>
            ((ISpanFormattable)value!).TryFormat(destination, out charsWritten, format, provider: null);

        bool ISpanFormattable.TryFormat(
            Span<char> destination,
            out int charsWritten,
            ReadOnlySpan<char> format,
            IFormatProvider? provider)
        {
            var text = format.Length switch
            {
                0 => InternalToString(this, null, null),
                1 when format[0] is 'D' or 'd' => InternalToString(this, "D", null),
                1 when format[0] is 'F' or 'f' => InternalToString(this, "F", null),
                1 when format[0] is 'G' or 'g' => InternalToString(this, "G", null),
                1 when format[0] is 'X' or 'x' => InternalToString(this, "X", null),
                _ => throw new FormatException(),
            };
            if (text.Length > destination.Length)
            {
                charsWritten = 0;
                return false;
            }

            for (var index = 0; index < text.Length; index++)
            {
                destination[index] = text[index];
            }
            charsWritten = text.Length;
            return true;
        }

        public static string Format(Type enumType, object value, string format) =>
            InternalFormat(ValidateEnumType(enumType), value, format);

        public static string? GetName(Type enumType, object value)
        {
            ArgumentNullException.ThrowIfNull(enumType);
            ArgumentNullException.ThrowIfNull(value);
            var valueType = value.GetType();
            var code = Type.GetTypeCode(valueType);
            if (code is not (TypeCode.SByte or TypeCode.Byte or TypeCode.Int16 or
                TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or
                TypeCode.UInt64 or TypeCode.Char))
                throw new ArgumentException("Value must be an enum or an integer type.", nameof(value));
            return EnumAlgorithms.GetName(InternalGetMetadata(ValidateEnumType(enumType)), ToUInt64(value, code));
        }

        // Adapted from upstream Enum.ToUInt64: signed values preserve their bits;
        // checked Convert.ToUInt64 would reject negative enum constants.
        private static ulong ToUInt64(object value, TypeCode code) => code switch
        {
            TypeCode.SByte => unchecked((ulong)(sbyte)value),
            TypeCode.Byte => (byte)value,
            TypeCode.Int16 => unchecked((ulong)(short)value),
            TypeCode.UInt16 => (ushort)value,
            TypeCode.Int32 => unchecked((ulong)(int)value),
            TypeCode.UInt32 => (uint)value,
            TypeCode.Int64 => unchecked((ulong)(long)value),
            TypeCode.UInt64 => (ulong)value,
            TypeCode.Char => (char)value,
            _ => throw new InvalidOperationException("Unknown enum underlying type."),
        };

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static string? GetName<TEnum>(TEnum value) where TEnum : struct, Enum =>
            InternalGetName(value);

        public static string[] GetNames(Type enumType) => InternalGetNames(ValidateEnumType(enumType));

        public static string[] GetNames<TEnum>() where TEnum : struct, Enum =>
            InternalGetNames<TEnum>();

        public static Type GetUnderlyingType(Type enumType) =>
            InternalGetUnderlyingType(ValidateEnumType(enumType));

        public static Array GetValues(Type enumType) => InternalGetValues(ValidateEnumType(enumType), false);

        public static Array GetValuesAsUnderlyingType(Type enumType) =>
            InternalGetValues(ValidateEnumType(enumType), true);

        public static Array GetValuesAsUnderlyingType<TEnum>() where TEnum : struct, Enum =>
            InternalGetValuesAsUnderlyingType<TEnum>();

        public static TEnum[] GetValues<TEnum>() where TEnum : struct, Enum =>
            InternalGetValues<TEnum>();

        public static bool IsDefined(Type enumType, object value)
        {
            ArgumentNullException.ThrowIfNull(enumType);
            ArgumentNullException.ThrowIfNull(value);
            var underlying = GetUnderlyingType(enumType);
            var valueType = value.GetType();
            if (valueType.IsEnum)
            {
                if (valueType != enumType)
                    throw new ArgumentException("Enum and value must have the same type.");
                valueType = GetUnderlyingType(valueType);
            }
            if (value is string name)
                return Array.IndexOf(GetNames(enumType), name) >= 0;
            var code = Type.GetTypeCode(valueType);
            if (code is not (TypeCode.SByte or TypeCode.Byte or TypeCode.Int16 or
                TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or
                TypeCode.UInt64 or TypeCode.Char))
                throw new InvalidOperationException("Unknown enum underlying type.");
            if (underlying != valueType)
                throw new ArgumentException("Value must have the enum's underlying type.");
            return InternalIsDefined(enumType, value);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsDefined<TEnum>(TEnum value) where TEnum : struct, Enum =>
            InternalIsDefined(value);

        public static object Parse(Type enumType, ReadOnlySpan<char> value) =>
            Parse(enumType, value.ToString(), false);

        public static object Parse(Type enumType, ReadOnlySpan<char> value, bool ignoreCase) =>
            Parse(enumType, value.ToString(), ignoreCase);

        public static object Parse(Type enumType, string value) =>
            Parse(enumType, value, false);

        public static object Parse(Type enumType, string value, bool ignoreCase)
        {
            var raw = EnumAlgorithms.Parse(
                InternalGetMetadata(ValidateEnumType(enumType)), value, ignoreCase);
            return InternalToObject(enumType, raw);
        }

        public static TEnum Parse<TEnum>(ReadOnlySpan<char> value) where TEnum : struct =>
            Parse<TEnum>(value.ToString(), false);

        public static TEnum Parse<TEnum>(ReadOnlySpan<char> value, bool ignoreCase)
            where TEnum : struct => Parse<TEnum>(value.ToString(), ignoreCase);

        public static TEnum Parse<TEnum>(string value) where TEnum : struct =>
            Parse<TEnum>(value, false);

        public static TEnum Parse<TEnum>(string value, bool ignoreCase) where TEnum : struct
        {
            ThrowIfNotEnum<TEnum>(nameof(TEnum));
            var raw = EnumAlgorithms.Parse(InternalGetMetadata<TEnum>(), value, ignoreCase);
            return Runtime.CompilerServices.Unsafe.As<ulong, TEnum>(ref raw);
        }

        public static object ToObject(Type enumType, byte value) =>
            InternalToObject(ValidateEnumType(enumType), value);

        public static object ToObject(Type enumType, short value) =>
            InternalToObject(ValidateEnumType(enumType), value);

        public static object ToObject(Type enumType, int value) =>
            InternalToObject(ValidateEnumType(enumType), value);

        public static object ToObject(Type enumType, long value) =>
            InternalToObject(ValidateEnumType(enumType), value);

        public static object ToObject(Type enumType, object value) =>
            InternalToObject(ValidateEnumType(enumType), value);

        public static object ToObject(Type enumType, sbyte value) =>
            InternalToObject(ValidateEnumType(enumType), value);

        public static object ToObject(Type enumType, ushort value) =>
            InternalToObject(ValidateEnumType(enumType), value);

        public static object ToObject(Type enumType, uint value) =>
            InternalToObject(ValidateEnumType(enumType), value);

        public static object ToObject(Type enumType, ulong value) =>
            InternalToObject(ValidateEnumType(enumType), value);

        public static bool TryFormat<TEnum>(
            TEnum value,
            Span<char> destination,
            out int charsWritten,
            ReadOnlySpan<char> format = default(System.ReadOnlySpan<char>)) where TEnum : struct
        {
            // Upstream throws from typeof(TEnum).GetEnumUnderlyingType(), for enumType.
            ThrowIfNotEnum<TEnum>("enumType");
            var metadata = InternalGetMetadata<TEnum>();
            var view = new EnumMetadataView(metadata);
            var raw = GetRawValue(ref value, view.UnderlyingTypeCode);
            var text = EnumAlgorithms.Format(metadata, raw, format.ToString());
            if (text.Length > destination.Length)
            {
                charsWritten = 0;
                return false;
            }

            for (var index = 0; index < text.Length; index++)
            {
                destination[index] = text[index];
            }
            charsWritten = text.Length;
            return true;
        }

        public static bool TryParse(
            Type enumType,
            ReadOnlySpan<char> value,
            bool ignoreCase,
            out object? result) =>
            TryParse(enumType, value.ToString(), ignoreCase, out result);

        public static bool TryParse(
            Type enumType,
            ReadOnlySpan<char> value,
            out object? result) =>
            TryParse(enumType, value.ToString(), false, out result);

        public static bool TryParse(
            Type enumType,
            string? value,
            bool ignoreCase,
            out object? result)
        {
            var metadata = InternalGetMetadata(ValidateEnumType(enumType));
            if (!EnumAlgorithms.TryParse(metadata, value, ignoreCase, out var raw))
            {
                result = null;
                return false;
            }

            result = InternalToObject(enumType, raw);
            return true;
        }

        public static bool TryParse(Type enumType, string? value, out object? result) =>
            TryParse(enumType, value, false, out result);

        public static bool TryParse<TEnum>(
            ReadOnlySpan<char> value,
            bool ignoreCase,
            out TEnum result) where TEnum : struct =>
            TryParse(value.ToString(), ignoreCase, out result);

        public static bool TryParse<TEnum>(
            ReadOnlySpan<char> value,
            out TEnum result) where TEnum : struct =>
            TryParse(value.ToString(), false, out result);

        public static bool TryParse<TEnum>(
            string? value,
            bool ignoreCase,
            out TEnum result) where TEnum : struct =>
            TryParseManaged(value, ignoreCase, out result);

        public static bool TryParse<TEnum>(string? value, out TEnum result) where TEnum : struct =>
            TryParseManaged(value, false, out result);

        private static bool TryParseManaged<TEnum>(
            string? value,
            bool ignoreCase,
            out TEnum result) where TEnum : struct
        {
            // Not a parse failure, so it throws rather than returning false, as upstream does.
            ThrowIfNotEnum<TEnum>(nameof(TEnum));
            if (!EnumAlgorithms.TryParse(
                    InternalGetMetadata<TEnum>(), value, ignoreCase, out var raw))
            {
                result = default;
                return false;
            }

            result = Runtime.CompilerServices.Unsafe.As<ulong, TEnum>(ref raw);
            return true;
        }

        // Upstream's ValidateRuntimeType: a Type that names no enum is rejected
        // before its enum metadata, which it lacks, is read.
        private static Type ValidateEnumType(Type enumType)
        {
            ArgumentNullException.ThrowIfNull(enumType);
            if (!enumType.IsEnum)
            {
                throw new ArgumentException(SR.Arg_MustBeEnum, nameof(enumType));
            }
            return enumType;
        }

        // Members whose TEnum is constrained only to a struct, so it may name no enum.
        private static void ThrowIfNotEnum<TEnum>(string parameterName) where TEnum : struct
        {
            if (!typeof(TEnum).IsEnum)
            {
                throw new ArgumentException(SR.Arg_MustBeEnum, parameterName);
            }
        }

        private static ulong GetRawValue<TEnum>(ref TEnum value, int typeCode)
            where TEnum : struct => typeCode switch
            {
                1 or 2 => Runtime.CompilerServices.Unsafe.As<TEnum, byte>(ref value),
                3 or 4 or 9 => Runtime.CompilerServices.Unsafe.As<TEnum, ushort>(ref value),
                5 or 6 => Runtime.CompilerServices.Unsafe.As<TEnum, uint>(ref value),
                7 or 8 => Runtime.CompilerServices.Unsafe.As<TEnum, ulong>(ref value),
                _ => throw new InvalidOperationException(),
            };

        bool IConvertible.ToBoolean(IFormatProvider? provider) => InternalToBoolean(this);

        char IConvertible.ToChar(IFormatProvider? provider) => InternalToChar(this);

        sbyte IConvertible.ToSByte(IFormatProvider? provider) => InternalToSByte(this);

        byte IConvertible.ToByte(IFormatProvider? provider) => InternalToByte(this);

        short IConvertible.ToInt16(IFormatProvider? provider) => InternalToInt16(this);

        ushort IConvertible.ToUInt16(IFormatProvider? provider) => InternalToUInt16(this);

        int IConvertible.ToInt32(IFormatProvider? provider) => InternalToInt32(this);

        uint IConvertible.ToUInt32(IFormatProvider? provider) => InternalToUInt32(this);

        long IConvertible.ToInt64(IFormatProvider? provider) => InternalToInt64(this);

        ulong IConvertible.ToUInt64(IFormatProvider? provider) => InternalToUInt64(this);

        float IConvertible.ToSingle(IFormatProvider? provider) => InternalToSingle(this);

        double IConvertible.ToDouble(IFormatProvider? provider) => InternalToDouble(this);

        decimal IConvertible.ToDecimal(IFormatProvider? provider) => InternalToDecimal(this);

        DateTime IConvertible.ToDateTime(IFormatProvider? provider) => InternalToDateTime(this);

        object IConvertible.ToType(Type conversionType, IFormatProvider? provider) =>
            Convert.DefaultToType(this, conversionType, provider);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern bool InternalEquals(Enum value, object? other);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern int InternalGetHashCode(Enum value);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern int InternalCompareTo(Enum value, object? other);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern TypeCode InternalGetTypeCode(Enum value);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern bool InternalHasFlag(Enum value, Enum flag);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern string InternalToString(
            Enum value, string? format, IFormatProvider? provider);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern string InternalFormat(Type enumType, object value, string format);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern string? InternalGetName(Type enumType, object value);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern string? InternalGetName<TEnum>(TEnum value)
            where TEnum : struct, Enum;

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern string[] InternalGetNames(Type enumType);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern string[] InternalGetNames<TEnum>() where TEnum : struct, Enum;

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern Type InternalGetUnderlyingType(Type enumType);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern Array InternalGetValues(Type enumType, bool underlyingType);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern Array InternalGetValuesAsUnderlyingType<TEnum>()
            where TEnum : struct, Enum;

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern TEnum[] InternalGetValues<TEnum>() where TEnum : struct, Enum;

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern bool InternalIsDefined(Type enumType, object value);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern bool InternalIsDefined<TEnum>(TEnum value)
            where TEnum : struct, Enum;

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern nint InternalGetMetadata<TEnum>() where TEnum : struct;

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern nint InternalGetMetadata(Type enumType);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern object InternalToObject(Type enumType, object value);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern bool InternalToBoolean(Enum value);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern char InternalToChar(Enum value);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern sbyte InternalToSByte(Enum value);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern byte InternalToByte(Enum value);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern short InternalToInt16(Enum value);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern ushort InternalToUInt16(Enum value);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern int InternalToInt32(Enum value);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern uint InternalToUInt32(Enum value);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern long InternalToInt64(Enum value);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern ulong InternalToUInt64(Enum value);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern float InternalToSingle(Enum value);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern double InternalToDouble(Enum value);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern decimal InternalToDecimal(Enum value);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern DateTime InternalToDateTime(Enum value);
    }

    public struct Void
    {
    }




}
