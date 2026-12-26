// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Runtime.InteropServices;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

internal sealed class NativeStringFormResolver : INativeStringFormResolver
{
    public NativeStringForm Resolve(UnmanagedType? marshalAs, MethodImportAttributes attributes, string method) =>
        NativeStringMarshalling.Form(marshalAs, attributes) ??
        throw NativeInteropRejection.For(method, NativeStringMarshalling.Mismatch);
}
