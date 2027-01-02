// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata;

internal interface IRawMethodBodyReader
{
    // A method's instructions; none for a method without a body, or whose body is no CIL.
    ImmutableArray<RawCilInstruction> Read(ManagedAssembly assembly, MethodDefinitionHandle method);
}
