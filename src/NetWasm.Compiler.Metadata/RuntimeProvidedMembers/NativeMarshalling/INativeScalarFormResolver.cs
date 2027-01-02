// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

internal interface INativeScalarFormResolver
{
    // The native form of a bool or char; a [MarshalAs] desktop .NET rejects for it fails the build.
    NativeScalarForm Resolve(CliTypeIdentity type, UnmanagedType? marshalAs, MethodImportAttributes attributes, string method);
}
