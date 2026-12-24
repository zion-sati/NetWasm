// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Runtime.InteropServices;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

internal interface INativeStringFormResolver
{
    // The native form of a string; a [MarshalAs] NetWasm does not convert one to fails the build.
    NativeStringForm Resolve(UnmanagedType? marshalAs, MethodImportAttributes attributes, string method);
}
