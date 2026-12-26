// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// A runtime-async method returns its task, which its body does not make.
internal sealed class RuntimeAsyncResultSeeder(IUnseenValueConnector unseen) : IMethodValueSeeder
{
    private readonly IUnseenValueConnector _unseen = unseen ?? throw new ArgumentNullException(nameof(unseen));

    public void Seed(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (method.Definition.IsRuntimeAsync)
            _unseen.Connect(ValueNodeKey.Return(method), method.Signature.ReturnSignatureType, "a runtime-async method's task");
    }
}
