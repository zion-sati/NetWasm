// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

// How desktop .NET's runtime marshalling passes a StringBuilder argument on Unix, which a marshalling stub repeats: as a
// native buffer of the builder's capacity holding its text, read back into the builder after the call.
internal static class NativeStringBuilderMarshalling
{
    public const string Mismatch =
        "Invalid managed/unmanaged type combination (StringBuilders must be paired with LPStr, LPWStr, or LPTStr).";

    public static bool IsStringBuilder(CliTypeIdentity type) => type.CoreLibFullName == "System.Text.StringBuilder";

    // The buffer's encoding, or null for a [MarshalAs] a StringBuilder cannot take.
    public static NativeStringBuilderForm? Form(UnmanagedType? marshalAs, MethodImportAttributes attributes) =>
        marshalAs == UnmanagedType.LPUTF8Str
            ? NativeStringBuilderForm.Utf8
            : NativeStringMarshalling.Form(marshalAs, attributes) switch
            {
                NativeStringForm.Utf8 => NativeStringBuilderForm.Ansi,
                NativeStringForm.Utf16 => NativeStringBuilderForm.Utf16,
                _ => null,
            };
}

// ANSI and UTF-8 hold the same bytes on Unix; desktop .NET grows a builder that is too small differently for each.
internal enum NativeStringBuilderForm
{
    Ansi,
    Utf8,
    Utf16,
}
