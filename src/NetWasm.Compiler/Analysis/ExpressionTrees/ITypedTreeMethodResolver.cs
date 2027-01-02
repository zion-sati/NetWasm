// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ExpressionTrees;

internal interface ITypedTreeMethodResolver
{
    // The generic method of the name on a core library class of expression trees, for the type.
    MethodInstanceModel Resolve(string typeName, string methodName, CliTypeIdentity type);
}
