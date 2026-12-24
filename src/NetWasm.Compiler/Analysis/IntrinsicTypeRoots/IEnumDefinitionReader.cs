// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

internal interface IEnumDefinitionReader
{
    // The type's definition when it is an enum, open or closed; null for any other type.
    TypeDefinitionModel? Read(CliTypeIdentity type);
}
