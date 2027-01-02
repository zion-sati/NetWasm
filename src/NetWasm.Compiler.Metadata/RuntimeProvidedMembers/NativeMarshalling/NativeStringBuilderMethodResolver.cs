// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

internal sealed class NativeStringBuilderMethodResolver(INativeMarshallingMethodFinder methods) : INativeStringBuilderMethodResolver
{
    private const string MarshalerName = "System.StubHelpers.StringBuilderMarshaler";

    private readonly INativeMarshallingMethodFinder _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    // ANSI and UTF-8 fill the same buffer.
    public NativeStringBuilderMethods Resolve(NativeStringBuilderForm form) => new(
        _methods.Find(MarshalerName, form == NativeStringBuilderForm.Utf16 ? "ConvertToNativeUni" : "ConvertToNativeUtf8"),
        _methods.Find(MarshalerName, form switch
        {
            NativeStringBuilderForm.Utf16 => "ConvertToManagedUni",
            NativeStringBuilderForm.Utf8 => "ConvertToManagedUtf8",
            _ => "ConvertToManagedAnsi",
        }));
}
