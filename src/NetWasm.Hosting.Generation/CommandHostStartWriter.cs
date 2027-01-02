// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Generation;

/// <summary>
/// Gives the argument of a command's <c>run</c>, an address that no JavaScript host has a use for: 0, which is a BigInt
/// for 64-bit addresses. Every other program is the next writer's.
/// </summary>
public sealed class CommandHostStartWriter : IHostStartWriter
{
    private readonly IHostStartWriter _others;

    public CommandHostStartWriter(IHostStartWriter others) => _others = others ?? throw new ArgumentNullException(nameof(others));

    public string Write(JavaScriptHostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Command is null) return _others.Write(request);
        return request.Interop.TargetLayout.ManagedReferenceSize == 8 ? "startArgument: 0n" : "startArgument: 0";
    }

    public ImmutableArray<HostHelper> FindHelpers(JavaScriptHostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Command is null ? _others.FindHelpers(request) : [];
    }
}
