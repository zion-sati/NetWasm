// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

internal interface INativeMarshallingMethodFinder
{
    // The one method of a CoreLib type with the name, and with the generic arity and parameter count where they are given.
    MethodInstanceModel Find(string typeName, string name, int? genericArity = null, int? parameterCount = null);
}
