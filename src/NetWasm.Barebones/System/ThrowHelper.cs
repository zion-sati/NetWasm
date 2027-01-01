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
    }

    internal enum ExceptionArgument { comparable }
}
