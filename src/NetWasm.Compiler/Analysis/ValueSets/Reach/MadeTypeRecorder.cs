// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

internal sealed class MadeTypeRecorder(IClassConstructorStarter classConstructors, ReceiverTypes receivers) : IMadeTypeRecorder
{
    private readonly IClassConstructorStarter _classConstructors = classConstructors ?? throw new ArgumentNullException(nameof(classConstructors));
    private readonly ReceiverTypes _receivers = receivers ?? throw new ArgumentNullException(nameof(receivers));

    public void Record(CliTypeIdentity type)
    {
        _classConstructors.Start(type);
        _receivers.Make(type);
    }
}
