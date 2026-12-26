// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>A delegate, which the import's line replaced with its function before it calls JavaScript.</summary>
public sealed class CallbackHostArgumentLifter : IHostArgumentLifter
{
    public HostArgument? Lift(string type, string name) =>
        type == HostCallbackTypes.Argument ? new([name], new(name)) : null;
}
