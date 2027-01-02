// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface INativeDelegateMarshallerResolver
{
    // CoreLib's marshaller of a structure's fields of the delegate type, or null for a type native code cannot call.
    CliTypeIdentity? Resolve(CliTypeIdentity delegateType);
}
