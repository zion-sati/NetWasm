// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;

namespace NetWasm.Compiler.Pipeline;

// The module calls only what it declares itself: nothing of the runtime's world.
internal sealed class UnhostedWorldNarrower : IPlatformWorldNarrower
{
    public PlatformWorldCapabilities Narrow(PlatformWorldCapabilities world, CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(world);
        return world with
        {
            EventLoop = false,
            MonotonicClock = false,
            ProcessExit = false,
            HostEventLoop = false,
            HostFilesCanComeLater = false,
            HostTakesOutput = false,
            HostGivesSymbols = false,
            Wasi = false,
        };
    }
}
