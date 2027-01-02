// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal sealed class DelegateInvokeClassifier(IDelegateTypeRecognizer delegates) : IDelegateInvokeClassifier
{
    private readonly IDelegateTypeRecognizer _delegates = delegates ?? throw new ArgumentNullException(nameof(delegates));

    public bool Classify(MethodInstanceModel callee)
    {
        ArgumentNullException.ThrowIfNull(callee);
        return callee.Definition.Name == "Invoke" && _delegates.Recognize(callee.DeclaringType);
    }
}
