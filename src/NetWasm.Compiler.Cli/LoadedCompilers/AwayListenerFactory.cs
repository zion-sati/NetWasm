// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class AwayListenerFactory(IConnectionListenerFactory listeners, string folder) : IConnectionListenerFactory
{
    private readonly IConnectionListenerFactory _listeners = listeners ?? throw new ArgumentNullException(nameof(listeners));
    private readonly string _folder = folder ?? throw new ArgumentNullException(nameof(folder));

    public IConnectionListener Create(string name) => new AwayListener(_listeners.Create(name), _folder);
}
