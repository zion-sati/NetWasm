// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System
{
    // How the files shared with NetWasm.CoreLib report a failed check. A barebones program stops there.
    internal static class ThrowHelper
    {
        internal static void ThrowArgumentOutOfRangeException() => TrapRuntime.Trap();
        internal static void ThrowArgumentOutOfRange_RoundingDigits(string name) => TrapRuntime.Trap();
        internal static void ThrowArgumentException_InvalidEnumValue(MidpointRounding mode) => TrapRuntime.Trap();
        internal static void ThrowOverflowException() => TrapRuntime.Trap();
        internal static void ThrowIndexOutOfRangeException() => TrapRuntime.Trap();
        internal static void ThrowArrayTypeMismatchException() => TrapRuntime.Trap();
        internal static void ThrowArgument_TypeContainsReferences(Type type) => TrapRuntime.Trap();
        internal static void ThrowArgumentNullException(ExceptionArgument argument) => TrapRuntime.Trap();
        internal static void ThrowArgumentException_DestinationTooShort() => TrapRuntime.Trap();
        internal static void ThrowArgumentException_Arg_CannotBeNaN() => TrapRuntime.Trap();
        internal static void ThrowArgumentException_Arg_CannotBeNaN(ExceptionArgument argument) => TrapRuntime.Trap();
        internal static void ThrowArgumentOutOfRange_BadHourMinuteSecond() => TrapRuntime.Trap();
        internal static void ThrowArgumentOutOfRange_BadYearMonthDay() => TrapRuntime.Trap();
        internal static void ThrowArgumentOutOfRange_DayNumber(int dayNumber) => TrapRuntime.Trap();
        internal static void ThrowArgumentOutOfRange_Month(int month) => TrapRuntime.Trap();
        internal static void ThrowArgumentOutOfRange_Range<T>(string parameterName, T value, T minInclusive, T maxInclusive) => TrapRuntime.Trap();
        internal static void ThrowArgumentOutOfRange_TimeSpanTooLong() => TrapRuntime.Trap();
        internal static void ThrowArgumentOutOfRange_Year() => TrapRuntime.Trap();
        internal static void ThrowOverflowException_NegateTwosCompNum() => TrapRuntime.Trap();
        internal static void ThrowOverflowException_TimeSpanDuration() => TrapRuntime.Trap();
        internal static void ThrowOverflowException_TimeSpanTooLong() => TrapRuntime.Trap();
    }

    internal enum ExceptionArgument { comparable, divisor, factor }
}
