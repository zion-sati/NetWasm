// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Tests.Correctness.TimeZoneInfoFacadeQualification;

// Runs every process with the given environment variables added, as a runner that a test hands to the desktop oracle or
// the NetWasm harness when their processes need a setting the test process does not have.
internal sealed class EnvironmentProcessRunner(
    IQualifiedProcessRunner inner,
    ImmutableDictionary<string, string> variables) : IQualifiedProcessRunner
{
    private readonly IQualifiedProcessRunner _inner = inner ?? throw new ArgumentNullException(nameof(inner));

    private readonly ImmutableDictionary<string, string> _variables =
        variables ?? throw new ArgumentNullException(nameof(variables));

    public QualifiedProcessResult Run(
        QualifiedProcessRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _inner.Run(
            request with { EnvironmentVariables = request.EnvironmentVariables.SetItems(_variables) },
            cancellationToken);
    }
}
