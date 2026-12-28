// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class PatchLedgerOpenerTests
{
    private static readonly CompilerOptions Reloading = EmissionFixtures.Options with { HotReloadAssemblies = ["App"] };

    private static readonly ProgramNumbers Numbers = new() { NextAddress = 5000, EndAddress = 5000 + 1024 * 1024, NextFunction = 700, EndFunction = 700 + 16_384 };

    [Fact]
    public void AHotReloadBuildLeavesItsReservesToEdits() =>
        Assert.Equal(new PatchLedger(5000, 5000 + 1024 * 1024, 12, 700, 700 + 16_384) { Strings = [], Functions = [] },
            new PatchLedgerOpener().Open(Reloading, 12, Numbers, []));

    // Of an edit's compile, whose program the last ones gave some.
    [Fact]
    public void TheStaticConstructorsThatEditsGaveAreHeld()
    {
        ImmutableArray<GivenStaticConstructor> given = [new(new(EmissionFixtures.App, 0x06000001), [])];

        Assert.Equal(given, new PatchLedgerOpener().Open(Reloading, 12, Numbers, given)!.StaticConstructors);
    }

    [Fact]
    public void ABuildWhoseEditsAddNothingHasNone()
    {
        Assert.Null(new PatchLedgerOpener().Open(EmissionFixtures.Options, 12, Numbers, []));
        Assert.Null(new PatchLedgerOpener().Open(Reloading with { VerifyCompiledUnits = true }, 12, Numbers, []));
        Assert.Throws<ArgumentNullException>("options", () => new PatchLedgerOpener().Open(null!, 12, Numbers, []));
        Assert.Throws<ArgumentNullException>("numbers", () => new PatchLedgerOpener().Open(Reloading, 12, null!, []));
    }
}
