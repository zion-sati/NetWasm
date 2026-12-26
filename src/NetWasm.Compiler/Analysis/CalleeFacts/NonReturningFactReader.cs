// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

// No code follows a call that never comes back (NonReturningCallRewriter).
internal sealed class NonReturningFactReader(IReturningMethodClassifier returning) : ICalleeFactReader
{
    private readonly IReturningMethodClassifier _returning = returning ?? throw new ArgumentNullException(nameof(returning));

    public string? Read(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return _returning.Classify(method) ? null : "never returns";
    }
}
