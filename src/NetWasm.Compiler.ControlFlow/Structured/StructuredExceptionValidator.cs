// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal sealed class StructuredExceptionValidator(
    IStructuredExceptionIdentityValidator identities,
    IStructuredExceptionGroupValidator groups,
    IStructuredExceptionReachabilityValidator reachability) : IStructuredExceptionValidator
{
    private readonly IStructuredExceptionIdentityValidator _identities = identities ?? throw new ArgumentNullException(nameof(identities));
    private readonly IStructuredExceptionGroupValidator _groups = groups ?? throw new ArgumentNullException(nameof(groups));
    private readonly IStructuredExceptionReachabilityValidator _reachability = reachability ?? throw new ArgumentNullException(nameof(reachability));

    public void Validate(StructuredMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        _identities.Validate(method);
        foreach (var (key, group) in method.ExceptionGroups) _groups.Validate(key, group, method);
        _reachability.Validate(method);
    }
}
