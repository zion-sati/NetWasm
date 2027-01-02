// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System
{
    // A character of text, as UTF-16 or UTF-8, for the files shared with NetWasm.CoreLib.
    internal interface IUtfChar<TSelf> where TSelf : unmanaged, IUtfChar<TSelf>
    {
        static abstract TSelf CastFrom(byte value);
        static abstract TSelf CastFrom(char value);
        static abstract TSelf CastFrom(int value);
        static abstract TSelf CastFrom(uint value);
        static abstract uint CastToUInt32(TSelf value);

        static abstract bool operator ==(TSelf left, TSelf right);
        static abstract bool operator !=(TSelf left, TSelf right);
        static abstract TSelf operator |(TSelf left, TSelf right);
    }

    public partial struct Char : IUtfChar<char>
    {
        static char IUtfChar<char>.CastFrom(byte value) => (char)value;
        static char IUtfChar<char>.CastFrom(char value) => value;
        static char IUtfChar<char>.CastFrom(int value) => (char)value;
        static char IUtfChar<char>.CastFrom(uint value) => (char)value;
        static uint IUtfChar<char>.CastToUInt32(char value) => value;
        static bool IUtfChar<char>.operator ==(char left, char right) => left == right;
        static bool IUtfChar<char>.operator !=(char left, char right) => left != right;
        static char IUtfChar<char>.operator |(char left, char right) => (char)(left | right);
    }

    public partial struct Byte : IUtfChar<byte>
    {
        static byte IUtfChar<byte>.CastFrom(byte value) => value;
        static byte IUtfChar<byte>.CastFrom(char value) => (byte)value;
        static byte IUtfChar<byte>.CastFrom(int value) => (byte)value;
        static byte IUtfChar<byte>.CastFrom(uint value) => (byte)value;
        static uint IUtfChar<byte>.CastToUInt32(byte value) => value;
        static bool IUtfChar<byte>.operator ==(byte left, byte right) => left == right;
        static bool IUtfChar<byte>.operator !=(byte left, byte right) => left != right;
        static byte IUtfChar<byte>.operator |(byte left, byte right) => (byte)(left | right);
    }

    public partial struct Int32
    {
        internal static int CreateTruncating<TChar>(TChar value) where TChar : unmanaged, IUtfChar<TChar> => (int)TChar.CastToUInt32(value);
    }
}
