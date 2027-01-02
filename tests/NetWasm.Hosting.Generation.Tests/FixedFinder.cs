// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation.Tests;

internal sealed class FixedFinder(string takes, string name) : IHostHelperFinder
{
    public HostHelper? Find(string type) => type == takes ? new("m", name) : null;
}
