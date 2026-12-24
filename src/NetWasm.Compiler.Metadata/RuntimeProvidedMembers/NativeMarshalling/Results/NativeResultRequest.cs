// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results;

/// <summary>A P/Invoke's result: its unmodified type, the native function's own, and what its import says of it.</summary>
/// <param name="ThroughPointer">Whether the native function writes the result through a leading pointer.</param>
internal sealed record NativeResultRequest(
    CliTypeIdentity Type,
    CliTypeIdentity Native,
    bool ThroughPointer,
    UnmanagedType? MarshalAs,
    MethodImportAttributes Attributes,
    string Method);
