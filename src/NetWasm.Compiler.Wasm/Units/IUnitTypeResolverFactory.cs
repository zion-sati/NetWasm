// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Units;

internal interface IUnitTypeResolverFactory
{
    // The resolver of one compile's types, whose field definitions name some of them.
    IUnitTypeResolver Create(IFieldRepository fields);
}
