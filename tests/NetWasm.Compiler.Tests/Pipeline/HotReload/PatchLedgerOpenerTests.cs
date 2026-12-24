// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class PatchLedgerOpenerTests
{
    private static readonly CompilerOptions Reloading = EmissionFixtures.Options with { HotReloadAssemblies = ["App"] };

    [Fact]
    public void AHotReloadBuildLeavesItsReservedDataToEdits() =>
        Assert.Equal(new PatchLedger(5000, 5000 + 1024 * 1024, 12) { Strings = [] }, new PatchLedgerOpener().Open(Reloading, 12, 5000 + 1024 * 1024));

    [Fact]
    public void ABuildWhoseEditsAddNothingHasNone()
    {
        Assert.Null(new PatchLedgerOpener().Open(EmissionFixtures.Options, 12, 5000));
        Assert.Null(new PatchLedgerOpener().Open(Reloading with { VerifyCompiledUnits = true }, 12, 5000));
        Assert.Throws<ArgumentNullException>("options", () => new PatchLedgerOpener().Open(null!, 12, 5000));
    }
}
