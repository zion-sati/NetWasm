// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

// A type whose initializer does nothing has none (TypeInitializerResolver).
internal sealed class EffectFreeInitializerFactReader(IEffectFreeTypeInitializerClassifier initializers) : ICalleeFactReader
{
    private readonly IEffectFreeTypeInitializerClassifier _initializers = initializers ?? throw new ArgumentNullException(nameof(initializers));

    public string? Read(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return method.Definition.Name == ".cctor" && _initializers.Classify(method.Definition) ? "no effect" : null;
    }
}
