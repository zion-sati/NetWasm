// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core;

/// <summary>Holds the runner of the process's own threads, which every compilation in it shares.</summary>
public static class LargeStackWorkRunnerFactory
{
    public static LargeStackWorkRunner Shared { get; } = new(new LargeStackThreadStarter());
}
