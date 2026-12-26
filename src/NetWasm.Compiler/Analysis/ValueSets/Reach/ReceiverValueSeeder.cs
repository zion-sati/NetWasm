// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// The object a method is called on is not followed.
internal sealed class ReceiverValueSeeder(IArgumentTypeReader arguments, IUnseenValueConnector unseen) : IMethodValueSeeder
{
    private readonly IArgumentTypeReader _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly IUnseenValueConnector _unseen = unseen ?? throw new ArgumentNullException(nameof(unseen));

    public void Seed(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (!method.Definition.IsStatic)
            _unseen.Connect(ValueNodeKey.Parameter(method, 0), _arguments.Read(method, 0), "the object a method is called on");
    }
}
