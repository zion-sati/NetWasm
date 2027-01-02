// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ExpressionTrees;

internal interface IBooleanOperatorResolver
{
    // The type's true or false operator on the type itself, or null where it declares none.
    MethodInstanceModel? Resolve(CliTypeIdentity type, bool isTrue);
}
