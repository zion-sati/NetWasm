// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

// How desktop .NET's runtime marshalling converts the elements of a P/Invoke's array argument on Unix, which a
// marshalling stub repeats: bool as a 4-byte BOOL or a byte; char, unless it is UTF-16, as UTF-8 text; and a string as a
// pointer to a UTF-8 or UTF-16 copy. A blittable element, and a UTF-16 char, passes as it is, in the array itself.
internal static class NativeArrayMarshalling
{
    public const string ArrayMismatch =
        "Invalid managed/unmanaged type combination (Arrays can only be marshaled as LPArray or ByValArray).";

    // Whether every element of the type converts, in some form: bool, char and string.
    public static bool Converts(CliTypeIdentity element) =>
        element.CanonicalName is "primitive:bool" or "primitive:char" or "primitive:string";

    // Whether the element is a char native code reads as the UTF-16 code unit it is.
    public static bool IsUtf16Char(CliTypeIdentity element, UnmanagedType? subtype, MethodImportAttributes attributes) =>
        element.CanonicalName == "primitive:char" &&
        NativeScalarMarshalling.Form(element, subtype, attributes) is { Conversion: NativeScalarConversion.None };

    // The form of a bool, char or string element, or null for an ArraySubType it cannot take.
    public static NativeArrayElementForm? Form(CliTypeIdentity element, UnmanagedType? subtype,
        MethodImportAttributes attributes) => element.CanonicalName switch
        {
            "primitive:bool" => subtype switch
            {
                null or UnmanagedType.Bool => NativeArrayElementForm.Boolean32,
                UnmanagedType.U1 or UnmanagedType.I1 => NativeArrayElementForm.Boolean8,
                _ => null,
            },
            "primitive:char" => NativeScalarMarshalling.Form(element, subtype, attributes) is null
                ? null
                : NativeArrayElementForm.AnsiChar,
            _ => subtype == UnmanagedType.LPUTF8Str ? null : NativeStringMarshalling.Form(subtype, attributes) switch
            {
                NativeStringForm.Utf8 => NativeArrayElementForm.Utf8String,
                NativeStringForm.Utf16 => NativeArrayElementForm.Utf16String,
                _ => null,
            },
        };

    // Why an element cannot take its ArraySubType, in desktop .NET's words where it rejects it too.
    public static string Mismatch(CliTypeIdentity element) => element.CanonicalName switch
    {
        "primitive:bool" => "Invalid managed/unmanaged type combination (Boolean[] must be paired with an ArraySubType of Bool, I1 or U1).",
        "primitive:char" => "Invalid managed/unmanaged type combination (Char[] must be paired with an ArraySubType of U1, I1, U2 or I2).",
        _ => "Invalid managed/unmanaged type combination (String[] must be paired with an ArraySubType of LPStr, LPWStr, or LPTStr).",
    };
}

internal enum NativeArrayElementForm
{
    // Any type native code reads as it is.
    Blittable,
    // A bool as a 4-byte BOOL.
    Boolean32,
    // A bool as one byte.
    Boolean8,
    // The chars as one run of UTF-8 bytes.
    AnsiChar,
    // A string as a pointer to a NUL-terminated UTF-8 copy, null for null.
    Utf8String,
    // A string as a pointer to a NUL-terminated UTF-16 copy, null for null.
    Utf16String,
}
