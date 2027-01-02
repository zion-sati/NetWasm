// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;

internal interface IProtectedCalleeClassifier
{
    // Whether a body that has exception regions may move, with them, into its callers.
    bool Supports(MethodInstanceModel method, CilMethodBody body);
}
