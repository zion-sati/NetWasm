// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

internal interface INativeHandleConstructorResolver
{
    // The constructor that makes a handle for the named position, a result or an out parameter.
    MethodInstanceModel Resolve(CliTypeIdentity type, HandleKind kind, string position, string method);
}
