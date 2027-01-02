// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class PipeListenerFactory(IPipeCreator pipes) : IConnectionListenerFactory
{
    private readonly IPipeCreator _pipes = pipes ?? throw new ArgumentNullException(nameof(pipes));

    public IConnectionListener Create(string name) => new PipeListener(name, _pipes);
}
