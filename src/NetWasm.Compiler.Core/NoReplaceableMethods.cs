// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core;

/// <summary>Every build but a hot-reload one: a method's body is the one it has.</summary>
public sealed class NoReplaceableMethods : IReplaceableMethodClassifier
{
    public bool IsReplaceable(MethodDefinitionModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return false;
    }
}
