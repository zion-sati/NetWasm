// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Tests;

// The encoding of a StringBuilder argument's native buffer, as desktop .NET on Unix chooses it.
public sealed class NativeStringBuilderMarshallingTests
{
    [Theory]
    [InlineData(null, MethodImportAttributes.None, nameof(NativeStringBuilderForm.Ansi))]
    [InlineData(UnmanagedType.LPStr, MethodImportAttributes.CharSetUnicode, nameof(NativeStringBuilderForm.Ansi))]
    [InlineData(UnmanagedType.LPUTF8Str, MethodImportAttributes.CharSetUnicode, nameof(NativeStringBuilderForm.Utf8))]
    [InlineData(null, MethodImportAttributes.CharSetUnicode, nameof(NativeStringBuilderForm.Utf16))]
    [InlineData(UnmanagedType.LPWStr, MethodImportAttributes.None, nameof(NativeStringBuilderForm.Utf16))]
    [InlineData(UnmanagedType.I4, MethodImportAttributes.None, null)]
    public void ABuilderTakesItsEncoding(UnmanagedType? marshalAs, MethodImportAttributes attributes, string? form) =>
        Assert.Equal(form, NativeStringBuilderMarshalling.Form(marshalAs, attributes)?.ToString());

    // A program's own type of the name is not CoreLib's.
    [Theory]
    [InlineData("NetWasm.CoreLib", "StringBuilder", true)]
    [InlineData("NetWasm.CoreLib", "Encoder", false)]
    [InlineData("Program", "StringBuilder", false)]
    public void OnlyCoreLibsStringBuilderIsOne(string assembly, string name, bool expected) =>
        Assert.Equal(expected, NativeStringBuilderMarshalling.IsStringBuilder(
            CliTypeIdentity.Named(new AssemblyIdentity(assembly), "System.Text", name, isValueType: false)));
}
