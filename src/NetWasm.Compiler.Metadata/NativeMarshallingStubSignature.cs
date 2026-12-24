// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Metadata;

// The parts of a marshalling stub's signature that its planner, its body and its call share.
internal static class NativeMarshallingStubSignature
{
    internal const string HandleRef = "System.Runtime.InteropServices.HandleRef";

    // The inner native method's token: the stub's own with the high bit set, which no metadata token has.
    public static int NativeMethodToken(int stubToken) => stubToken | unchecked((int)0x80000000);

    // A delegate type's callback: Invoke's token in a table metadata does not have, apart from the stub's above.
    public static int DelegateCallbackToken(int invokeToken) => invokeToken & 0x00FFFFFF | unchecked((int)0xA6000000);

    // A struct a stub may lay out natively: a named value type other than HandleRef, which passes as its handle.
    internal static bool IsStruct(CliTypeIdentity type) =>
        type.IsValueType && type.Shape == CliTypeShape.Named && type.FullName != HandleRef;
}
