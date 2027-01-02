// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System
{
    // What the files shared with NetWasm.CoreLib throw. nwc makes each `throw` of this library stop the program instead, so none of
    // these is ever an object, and a program that calls such a method needs no exceptions.
    internal sealed class ArgumentOutOfRangeException : Exception
    {
        internal ArgumentOutOfRangeException(string parameter) { }
        internal ArgumentOutOfRangeException(string parameter, string message) { }

        internal static void ThrowIfGreaterThan(byte value, byte other)
        {
            if (value > other) TrapRuntime.Trap();
        }
    }

    internal sealed class ArgumentException : Exception
    {
        internal ArgumentException(string message) { }
        internal ArgumentException(string message, string parameter) { }
    }

    internal sealed class ArithmeticException : Exception { internal ArithmeticException(string message) { } }
    internal sealed class DivideByZeroException : Exception { }
    internal sealed class OverflowException : Exception { internal OverflowException(string message) { } }
    internal sealed class NullReferenceException : Exception { }
    internal sealed class FormatException : Exception
    {
        internal FormatException() { }
        internal FormatException(string message) { }
    }

    internal sealed class PlatformNotSupportedException : Exception { }
    internal sealed class InvalidOperationException : Exception { internal InvalidOperationException(string message) { } }

    // nwc's own: a generic method that calls itself with a larger type each time is compiled a few levels deep (NW1021), and the call
    // past them throws this.
    internal sealed class TypeLoadException(string message) : Exception(message) { }

    internal static class SR
    {
        internal const string ArgumentOutOfRange_NeedNonNegNum = "";
        internal const string Arithmetic_NaN = "";
        internal const string Overflow_NegateTwosCompNum = "";
        internal const string Arg_OleAutDateInvalid = "";
        internal const string Arg_OleAutDateScale = "";
        internal const string ArgumentOutOfRange_AddValue = "";
        internal const string ArgumentOutOfRange_DateArithmetic = "";
        internal const string ArgumentOutOfRange_DateTimeBadMonths = "";
        internal const string ArgumentOutOfRange_DateTimeBadTicks = "";
        internal const string ArgumentOutOfRange_DateTimeBadYears = "";
        internal const string ArgumentOutOfRange_FileTimeInvalid = "";
        internal const string ArgumentOutOfRange_Range = "";
        internal const string ArgumentOutOfRange_TimeOnlyBadTicks = "";
        internal const string Arg_DecBitCtor = "";
        internal const string Arg_GuidArrayCtor = "";
        internal const string ArgumentOutOfRange_DecimalRound = "";
        internal const string Overflow_Currency = "";
        internal const string Overflow_Int32 = "";
        internal const string Overflow_Int64 = "";
        internal const string Overflow_UInt32 = "";
        internal const string Overflow_UInt64 = "";
        internal const string Format_InvalidGuidFormatSpecification = "";
        internal const string Argument_InvalidDateTimeKind = "";
        internal const string Argument_OffsetLocalMismatch = "";
        internal const string Argument_OffsetOutOfRange = "";
        internal const string Argument_OffsetPrecision = "";
        internal const string Argument_OffsetUtcMismatch = "";
        internal const string Argument_UTCOutOfRange = "";
        internal const string NotSupported_CannotCallEqualsOnSpan = "";
        internal const string NotSupported_CannotCallGetHashCodeOnSpan = "";

        internal static string Format<T>(string resourceFormat, T value) => resourceFormat;
        internal static string Format<T>(string resourceFormat, T value1, T value2) => resourceFormat;
    }
}
