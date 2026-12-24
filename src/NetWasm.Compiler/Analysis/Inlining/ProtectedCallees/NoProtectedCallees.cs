// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;

// Every method with exception regions stays a call.
internal sealed class NoProtectedCallees : IProtectedCalleeClassifier
{
    public static NoProtectedCallees Instance { get; } = new();

    private NoProtectedCallees()
    {
    }

    public bool Supports(MethodInstanceModel method, CilMethodBody body) => false;
}
