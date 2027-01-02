// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// What the files shared with NetWasm.CoreLib ask of processors that WebAssembly is not. Nothing here ever runs, and nwc leaves out
// what follows a test of IsSupported.
#pragma warning disable CS9113
namespace System.Runtime.Intrinsics
{
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    internal sealed class CompExactlyDependsOnAttribute(Type intrinsicsTypeUsedInHelperFunction) : Attribute { }

    internal readonly struct Vector64<T>
    {
        internal Vector64<byte> AsByte() => default;
        internal T ToScalar() => default;
    }

    internal static class Vector64
    {
        internal static Vector64<T> Create<T>(T value) => default;
        internal static Vector64<T> CreateScalar<T>(T value) => default;
        internal static Vector64<T> CreateScalarUnsafe<T>(T value) => default;
    }
}

namespace System.Runtime.Intrinsics.Arm
{
    internal static class ArmBase
    {
        internal static bool IsSupported => false;
        internal static int LeadingZeroCount(uint value) => 0;
        internal static uint ReverseElementBits(uint value) => 0;

        internal static class Arm64
        {
            internal static bool IsSupported => false;
            internal static int LeadingZeroCount(ulong value) => 0;
            internal static ulong ReverseElementBits(ulong value) => 0;
            internal static long MultiplyHigh(long left, long right) => 0;
            internal static ulong MultiplyHigh(ulong left, ulong right) => 0;
        }
    }

    internal static class AdvSimd
    {
        internal static bool IsSupported => false;
        internal static Vector64<byte> PopCount(Vector64<byte> value) => default;
        internal static Vector64<T> RoundAwayFromZeroScalar<T>(Vector64<T> value) => default;

        internal static class Arm64
        {
            internal static bool IsSupported => false;
            internal static Vector64<byte> AddAcross(Vector64<byte> value) => default;
            internal static Vector128<byte> VectorTableLookup((Vector128<byte>, Vector128<byte>) table, Vector128<byte> byteIndexes) => default;
        }
    }
}

namespace System.Runtime.Intrinsics.Wasm
{
    // nwc implements BitOperations' members with the same instructions.
    internal static class WasmBase
    {
        internal static bool IsSupported => false;
        internal static int LeadingZeroCount(uint value) => 0;
        internal static int LeadingZeroCount(ulong value) => 0;
        internal static int TrailingZeroCount(uint value) => 0;
        internal static int TrailingZeroCount(ulong value) => 0;
    }
}

namespace System.Runtime.Intrinsics.X86
{
    internal static class X86Base
    {
        internal static bool IsSupported => false;
        internal static uint BitScanForward(uint value) => 0;
        internal static uint BitScanReverse(uint value) => 0;
        internal static (uint Quotient, uint Remainder) DivRem(uint lower, uint upper, uint divisor) => default;

        internal static class X64
        {
            internal static bool IsSupported => false;
            internal static ulong BitScanForward(ulong value) => 0;
            internal static ulong BitScanReverse(ulong value) => 0;
            internal static (ulong Quotient, ulong Remainder) DivRem(ulong lower, ulong upper, ulong divisor) => default;
            internal static (ulong Lower, ulong Upper) BigMul(ulong left, ulong right) => default;
            internal static (long Lower, long Upper) BigMul(long left, long right) => default;
        }
    }

    internal static class Ssse3 { internal static bool IsSupported => false; }

    internal static class Lzcnt
    {
        internal static bool IsSupported => false;
        internal static uint LeadingZeroCount(uint value) => 0;

        internal static class X64
        {
            internal static bool IsSupported => false;
            internal static ulong LeadingZeroCount(ulong value) => 0;
        }
    }

    internal static class Popcnt
    {
        internal static bool IsSupported => false;
        internal static uint PopCount(uint value) => 0;

        internal static class X64
        {
            internal static bool IsSupported => false;
            internal static ulong PopCount(ulong value) => 0;
        }
    }

    internal static class Bmi1
    {
        internal static bool IsSupported => false;
        internal static uint TrailingZeroCount(uint value) => 0;

        internal static class X64
        {
            internal static bool IsSupported => false;
            internal static ulong TrailingZeroCount(ulong value) => 0;
        }
    }

    internal static class Bmi2
    {
        internal static class X64
        {
            internal static bool IsSupported => false;
            internal static unsafe ulong MultiplyNoFlags(ulong left, ulong right, ulong* low) => 0;
        }
    }
}
