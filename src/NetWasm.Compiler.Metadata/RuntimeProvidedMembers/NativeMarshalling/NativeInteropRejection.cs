// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// The build error for a native signature NetWasm does not marshal.
internal static class NativeInteropRejection
{
    public static CompilerException For(string method, string message) => new(new(DiagnosticCode.NativeInterop, message, method));
}
