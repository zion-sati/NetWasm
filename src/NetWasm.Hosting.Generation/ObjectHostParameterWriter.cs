// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Passes an object as a handle its JSObject owns once the program is entered.</summary>
public sealed class ObjectHostParameterWriter : IHostParameterWriter
{
    private const string Module = "host-argument-lowering.mjs";

    public HostParameter? Write(string type, string argument, string variable) => type == "object"
        ? new([variable], $"{variable} = lowerHandle(host, checkObject({argument}));", null, $"releaseHandle(host, {variable});",
            [new(Module, "lowerHandle"), new("host-value-checking.mjs", "checkObject"), new(Module, "releaseHandle")])
        : null;
}
