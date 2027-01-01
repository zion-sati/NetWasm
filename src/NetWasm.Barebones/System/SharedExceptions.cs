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
    }

    internal sealed class NotSupportedException : Exception { internal NotSupportedException(string message) { } }
    internal sealed class ArithmeticException : Exception { internal ArithmeticException(string message) { } }
    internal sealed class OverflowException : Exception { internal OverflowException(string message) { } }
    internal sealed class NullReferenceException : Exception { }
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
        internal const string NotSupported_CannotCallEqualsOnSpan = "";
        internal const string NotSupported_CannotCallGetHashCodeOnSpan = "";
    }
}
