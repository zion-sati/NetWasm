// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// The CIL that converts the reference on the stack, a field of a stub's struct, to the pointer its native copy holds, and back.
internal static class NativeReferenceConversions
{
    public static ImmutableArray<CilBodyElement> ToNative(NativeReferenceKind kind, CliTypeIdentity type, NativeMarshallingMembers members) =>
        kind == NativeReferenceKind.Delegate
            ? NativeDelegateConversions.ToNative(type, members)
            : [Call(kind == NativeReferenceKind.Utf8Pointer ? members.StringToUtf8 : members.StringToUtf16)];

    public static ImmutableArray<CilBodyElement> ToManaged(NativeReferenceKind kind, CliTypeIdentity type, NativeMarshallingMembers members) =>
        kind == NativeReferenceKind.Delegate
            ? NativeDelegateConversions.ToManaged(type, members)
            : [Call(kind == NativeReferenceKind.Utf8Pointer ? members.PtrToStringUtf8 : members.PtrToStringUtf16)];
}
