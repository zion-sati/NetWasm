// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class TypeRegistrationPlannerTests
{
    private static readonly RuntimeImportSelection Imports = new(WasmModuleProfile.CoreApplication, false);

    // The runtime knows a Type object by its type's number, which the table has to hold first.
    [Fact]
    public void TheTableComesBeforeTheTypeObjects()
    {
        var calls = new TypeRegistrationPlanner(EmissionFixtures.Fake<IRuntimeImportResolver>(static (_, arguments) =>
        {
            Assert.Equal(Imports, arguments[1]);
            return (int)(RuntimeImportSymbol)arguments[0]!;
        })).Plan(4096, [new(8, 1, 16), new(40, 2, 16)], Imports);

        Assert.Equal(
            [
                ((int)RuntimeImportSymbol.ExtendTypes, "4096a"),
                ((int)RuntimeImportSymbol.RegisterTypeObjects, "8a 1 16"),
                ((int)RuntimeImportSymbol.RegisterTypeObjects, "40a 2 16"),
            ],
            calls.Select(static call => (call.Function, string.Join(' ', call.Arguments.Select(static argument => argument.IsAddress ? $"{argument.Value}a" : $"{argument.Value}")))));
    }

    [Fact]
    public void NeedsItsCollaborators() => Assert.Throws<ArgumentNullException>("runtimeImports", () => new TypeRegistrationPlanner(null!));
}
