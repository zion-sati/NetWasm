// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation.Tests;

internal static class HostCallees
{
    public static IHostCalleeWriter Create() => new CompositeHostCalleeWriter(
        [new ModuleHostCalleeWriter(), new ServiceHostCalleeWriter(HostServices.All), new GlobalHostCalleeWriter()]);
}
