// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// Its arguments are any, and an object a constructor is called on was made.
internal sealed class BoundaryOpener(
    RunningCode code,
    IUnseenValueConnector unseen,
    IArgumentTypeReader arguments,
    IMadeTypeRecorder made) : IBoundaryOpener
{
    private readonly RunningCode _code = code ?? throw new ArgumentNullException(nameof(code));
    private readonly IUnseenValueConnector _unseen = unseen ?? throw new ArgumentNullException(nameof(unseen));
    private readonly IArgumentTypeReader _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly IMadeTypeRecorder _made = made ?? throw new ArgumentNullException(nameof(made));
    private readonly HashSet<string> _opened = new(StringComparer.Ordinal);

    public void Open(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (!_opened.Add(method.CanonicalName)) return;
        _code.Reach(method);
        for (var argument = 0; argument < method.ArgumentCount; argument++)
        {
            _unseen.Connect(ValueNodeKey.Parameter(method, argument), _arguments.Read(method, argument),
                "an argument of a method called from outside the program's code");
        }
        if (method.Definition is { Name: ".ctor", IsStatic: false }) _made.Record(method.DeclaringType);
    }
}
