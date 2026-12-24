// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Worlds;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Tests.Catalogs;

// Interfaces, functions and the failure every catalog contract violation raises.
internal static class WitCatalogShapes
{
    public static WitInterface Interface(int id, string name, params WitFunction[] functions) =>
        new(id, name, "wasi:test@1.2.3", [], [.. functions]);

    public static WitInterface InterfaceWithFunctions(ImmutableArray<WitFunction> functions) =>
        new(0, "api", "wasi:test@1.2.3", [], functions);

    public static WitFunction Function(string name, ImmutableArray<WitParameter> parameters, WitTypeReference? result) =>
        new(name, parameters, result, new("freestanding"));

    public static void AssertContractFailure(Action action)
    {
        var exception = Assert.Throws<CompilerException>(action);
        Assert.Equal("NW1009", exception.Diagnostic.Id);
    }
}
