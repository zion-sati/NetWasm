// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Analysis.Constants;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class KeptSuspensionReaderTests
{
    private static readonly SuspensionPoint Old = new(1, "old", "");
    private static readonly SuspensionPoint New = new(1, "new", "");

    // A call of a method an edit took away may still wait, unless the program starts again.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARunningProgramKeepsThePlacesOfMethodsItLost(bool startsAgain)
    {
        var program = SoleAllocatedTypeFixtures.Program(SoleAllocatedTypeFixtures.Trivial()) with { Suspensions = Points(New, "Load") };

        var kept = new KeptSuspensionReader().Read(new("units", CompilationInputs.Empty with { Suspensions = Points(Old, "Load", "Gone") },
            CompilationInputs.Empty, null!)
        { StartsAgain = startsAgain }, program);

        Assert.Equal(startsAgain ? ["Load"] : ["Gone", "Load"], kept.Keys.Order(StringComparer.Ordinal));
        Assert.Equal([New], kept["Load"]);
        if (!startsAgain) Assert.Equal([Old], kept["Gone"]);
    }

    [Fact]
    public void RequiresInputsAndAProgram()
    {
        Assert.Throws<ArgumentNullException>(() => new KeptSuspensionReader().Read(null!, SoleAllocatedTypeFixtures.Program(SoleAllocatedTypeFixtures.Trivial())));
        Assert.Throws<ArgumentNullException>(() => new KeptSuspensionReader().Read(new("units", CompilationInputs.Empty, CompilationInputs.Empty, null!), null!));
    }

    private static FrozenDictionary<string, ImmutableArray<SuspensionPoint>> Points(SuspensionPoint point, params string[] methods) =>
        methods.ToFrozenDictionary(method => method, _ => ImmutableArray.Create(point));
}
