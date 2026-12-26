// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Lowers a scalar with its type's own helper, which checks the value.</summary>
public sealed class ScalarHostValueLowerer : IHostValueLowerer
{
    private readonly IHostHelperFinder _functions;

    public ScalarHostValueLowerer(IHostHelperFinder functions) =>
        _functions = functions ?? throw new ArgumentNullException(nameof(functions));

    public HostExpression? Lower(string type, string value) =>
        _functions.Find(type) is { } function ? new($"{function.Name}({value})", [function]) : null;
}
