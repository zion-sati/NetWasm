// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Tests;

// The native form of a P/Invoke's array elements and the ArraySubTypes each takes, as desktop .NET on Unix converts them.
public sealed class NativeArrayMarshallingTests
{
    [Theory]
    [InlineData("bool", null, MethodImportAttributes.None, nameof(NativeArrayElementForm.Boolean32))]
    [InlineData("bool", UnmanagedType.Bool, MethodImportAttributes.None, nameof(NativeArrayElementForm.Boolean32))]
    [InlineData("bool", UnmanagedType.U1, MethodImportAttributes.None, nameof(NativeArrayElementForm.Boolean8))]
    [InlineData("bool", UnmanagedType.I1, MethodImportAttributes.None, nameof(NativeArrayElementForm.Boolean8))]
    [InlineData("bool", UnmanagedType.VariantBool, MethodImportAttributes.None, null)]
    [InlineData("char", null, MethodImportAttributes.CharSetAnsi, nameof(NativeArrayElementForm.AnsiChar))]
    [InlineData("char", UnmanagedType.U1, MethodImportAttributes.CharSetUnicode, nameof(NativeArrayElementForm.AnsiChar))]
    [InlineData("char", UnmanagedType.I4, MethodImportAttributes.None, null)]
    [InlineData("string", null, MethodImportAttributes.None, nameof(NativeArrayElementForm.Utf8String))]
    [InlineData("string", UnmanagedType.LPStr, MethodImportAttributes.CharSetUnicode, nameof(NativeArrayElementForm.Utf8String))]
    [InlineData("string", null, MethodImportAttributes.CharSetUnicode, nameof(NativeArrayElementForm.Utf16String))]
    [InlineData("string", UnmanagedType.LPWStr, MethodImportAttributes.None, nameof(NativeArrayElementForm.Utf16String))]
    [InlineData("string", UnmanagedType.LPUTF8Str, MethodImportAttributes.None, null)]
    [InlineData("string", UnmanagedType.I4, MethodImportAttributes.None, null)]
    public void AnElementTakesItsNativeForm(string element, UnmanagedType? subtype, MethodImportAttributes attributes, string? form)
    {
        var type = Primitive(element);

        Assert.True(NativeArrayMarshalling.Converts(type));
        Assert.Equal(form, NativeArrayMarshalling.Form(type, subtype, attributes)?.ToString());
    }

    // Only a char native code reads as UTF-16 passes as it is.
    [Theory]
    [InlineData("char", null, MethodImportAttributes.CharSetUnicode, true)]
    [InlineData("char", UnmanagedType.U2, MethodImportAttributes.None, true)]
    [InlineData("char", UnmanagedType.I2, MethodImportAttributes.None, true)]
    [InlineData("char", null, MethodImportAttributes.None, false)]
    [InlineData("char", UnmanagedType.I4, MethodImportAttributes.CharSetUnicode, false)]
    [InlineData("u2", null, MethodImportAttributes.CharSetUnicode, false)]
    public void OnlyAWideCharIsUtf16(string element, UnmanagedType? subtype, MethodImportAttributes attributes, bool utf16) =>
        Assert.Equal(utf16, NativeArrayMarshalling.IsUtf16Char(Primitive(element), subtype, attributes));

    [Theory]
    [InlineData("bool", "Boolean[] must be paired")]
    [InlineData("char", "Char[] must be paired")]
    [InlineData("string", "String[] must be paired")]
    public void AMismatchNamesTheElement(string element, string reason) =>
        Assert.Contains(reason, NativeArrayMarshalling.Mismatch(Primitive(element)), StringComparison.Ordinal);

    [Fact]
    public void ABlittableElementDoesNotConvert() => Assert.False(NativeArrayMarshalling.Converts(Primitive("i4")));

    private static CliTypeIdentity Primitive(string name) => name == "string"
        ? CliTypeIdentity.Primitive(name, CliValueKind.ManagedReference, isValueType: false)
        : CliTypeIdentity.Primitive(name, CliValueKind.I4);
}
