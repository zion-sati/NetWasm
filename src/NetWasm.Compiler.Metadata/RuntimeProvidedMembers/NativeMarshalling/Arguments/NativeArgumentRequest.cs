// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;

/// <summary>A parameter of a P/Invoke: its unmodified type, its type in the native signature, and what its import says of it.</summary>
internal sealed record NativeArgumentRequest(
    int Argument,
    CliTypeIdentity Type,
    CliTypeIdentity Native,
    UnmanagedType? MarshalAs,
    UnmanagedType? ArrayElement,
    MethodImportAttributes Attributes,
    NativeParameterFlow Flow,
    string Method)
{
    // A value without [In] or [Out] goes in, and one by reference both ways, as on desktop .NET.
    public bool GoesIn => Flow == NativeParameterFlow.None || (Flow & NativeParameterFlow.In) != 0;
    public bool ComesBack => Flow == NativeParameterFlow.None || IsOut;
    public bool IsOut => (Flow & NativeParameterFlow.Out) != 0;

    // The unmodified type a by-reference parameter refers to, or null for one by value.
    public CliTypeIdentity? Referent => Type.Shape == CliTypeShape.ManagedByReference ? Type.ElementType!.Unmodified() : null;
}
