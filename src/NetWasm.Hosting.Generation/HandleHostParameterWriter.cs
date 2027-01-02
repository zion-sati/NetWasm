// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Passes a value as a handle that ends with the call.</summary>
public sealed class HandleHostParameterWriter : IHostParameterWriter
{
    private const string Module = "host-argument-lowering.mjs";

    private readonly IReadOnlyDictionary<string, HostHelper> _checks;

    public HandleHostParameterWriter(IReadOnlyDictionary<string, HostHelper> checks) =>
        _checks = checks ?? throw new ArgumentNullException(nameof(checks));

    public HostParameter? Write(string type, string argument, string variable) => _checks.TryGetValue(type, out var check)
        ? new([variable], $"{variable} = lowerHandle(host, {check.Name}({argument}));", $"releaseHandle(host, {variable});", null,
            [new(Module, "lowerHandle"), check, new(Module, "releaseHandle")])
        : null;
}
