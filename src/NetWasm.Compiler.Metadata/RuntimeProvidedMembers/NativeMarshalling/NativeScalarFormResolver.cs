// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

internal sealed class NativeScalarFormResolver : INativeScalarFormResolver
{
    public NativeScalarForm Resolve(CliTypeIdentity type, UnmanagedType? marshalAs, MethodImportAttributes attributes, string method) =>
        NativeScalarMarshalling.Form(type, marshalAs, attributes) ??
        throw NativeInteropRejection.For(method, NativeScalarMarshalling.Mismatch(type, marshalAs)!);
}
