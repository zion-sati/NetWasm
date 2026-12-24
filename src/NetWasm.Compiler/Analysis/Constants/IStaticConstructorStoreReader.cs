// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// Reads what a type's static constructor stores in the type's own static fields.
internal interface IStaticConstructorStoreReader
{
    StaticConstructorStores Read(TypeDefinitionModel owner);
}
