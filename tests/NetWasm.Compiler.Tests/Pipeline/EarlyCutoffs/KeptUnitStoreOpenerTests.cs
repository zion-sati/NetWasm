// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class KeptUnitStoreOpenerTests
{
    private static readonly Guid Compile = Guid.NewGuid();

    [Fact]
    public void TheUnitsOfTheCompileAreOpened()
    {
        var kept = Store(Compile);

        Assert.Same(kept, Opener(kept).Open("obj", Compile));
    }

    [Fact]
    public void AnotherCompilesUnitsAreNone()
    {
        var opened = Opener(Store(Guid.NewGuid())).Open("obj", Compile);

        Assert.Equal((0, Guid.Empty), (opened.Count, opened.Compile));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("stores", () => new KeptUnitStoreOpener(null!));
        Assert.Throws<ArgumentNullException>("directory", () => Opener(Store(Compile)).Open(null!, Compile));
    }

    private static KeptUnitStoreOpener Opener(UnitStore store) => new(EmissionFixtures.Fake<IUnitStoreLoader>((_, arguments) =>
    {
        Assert.Equal("obj", arguments[0]);
        return store;
    }));

    private static UnitStore Store(Guid compile) => new([], 0, 0, [], [], [], 7, 1) { Compile = compile };
}
