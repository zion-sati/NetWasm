// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Symbols;

// Reads a defined type's Type.Name and Type.Namespace.
internal interface IRuntimeTypeNameReader
{
    (string Name, string? Namespace) Read(TypeDefinitionModel definition);
}
