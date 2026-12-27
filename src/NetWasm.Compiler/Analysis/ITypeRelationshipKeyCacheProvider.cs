// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis;

internal interface ITypeRelationshipKeyCacheProvider
{
    // What a resolver over the program's definitions starts from.
    TypeRelationshipKeyCache Get();
}
