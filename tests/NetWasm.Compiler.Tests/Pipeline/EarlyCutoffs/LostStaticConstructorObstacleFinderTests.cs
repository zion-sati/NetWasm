// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class LostStaticConstructorObstacleFinderTests
{
    [Fact]
    public void AStaticConstructorTheProgramHasAndTheSourceNoLongerIsOne()
    {
        Assert.Null(Find(1, 2));
        Assert.Null(Find(2));
        Assert.Equal("C::.cctor is gone", Find(1));
        // Of an assembly that was read without its bodies, nothing is known to be gone.
        Assert.Null(Find());
        Assert.Null(Find("Other", 1));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new LostStaticConstructorObstacleFinder();

        Assert.Throws<ArgumentNullException>("request", () => finder.Find(null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(new(EmissionFixtures.Options, null!, null!, StageFixtures.Inputs), null!));
    }

    // The program has a method 1 and a static constructor 2.
    private static string? Find(params int[] bodies) => Find("App", bodies);

    private static string? Find(string assembly, params int[] bodies) => new LostStaticConstructorObstacleFinder().Find(new(EmissionFixtures.Options, null!, null!,
        StageFixtures.Inputs with
        {
            Previous = CompilationInputs.Empty with
            {
                Contributions = new Dictionary<string, MethodContributionRecord> { ["C::Read"] = new("App", 1, default), ["C::.cctor"] = new("App", 2, default) }
                    .ToFrozenDictionary(StringComparer.Ordinal),
            },
            Current = new([new(assembly, default, bodies.Length == 0 ? null : new(default, bodies.ToFrozenDictionary(static token => token, static _ => default(InputFingerprint))))]),
        }), EditedMethodFixtures.Metadata());
}
