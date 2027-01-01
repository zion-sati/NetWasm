// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;

namespace NetWasm.Compiler.Pipeline;

// A plain core module has no runtime world to call: it calls only its WIT world.
internal sealed class PlainCoreModuleWorldNarrower(IPlatformWorldNarrower unhosted) : IPlatformWorldNarrower
{
    private readonly IPlatformWorldNarrower _unhosted = unhosted ?? throw new ArgumentNullException(nameof(unhosted));

    public PlatformWorldCapabilities Narrow(PlatformWorldCapabilities world, CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(options);
        return options.PlainCoreModule ? _unhosted.Narrow(world, options) : world;
    }
}
