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
        Assert.Null(Find("Another", 1));
    }

    // As in a compiler that reads the last compile from its files, where no assembly's detail is the last one's own.
    [Fact]
    public void EveryChangedAssemblyIsLookedAtAndTheFirstByNameIsNamed()
    {
        var own = Detail(1);

        Assert.Equal("A::.cctor is gone", Find([new("App", default, own)], [new("App", default, Detail(1)), new("Other", default, Detail(4))]));
        Assert.Equal("C::.cctor is gone", Find([new("App", default, own)], [new("App", default, Detail(1)), new("Other", default, Detail(3, 4))]));
        // The last compile's own detail has lost nothing.
        Assert.Equal("A::.cctor is gone", Find([new("App", default, own)], [new("App", default, own), new("Other", default, Detail(4))]));
        Assert.Null(Find([new("App", default, own)], [new("App", default, own)]));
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

    private static string? Find(string assembly, params int[] bodies) => Find([], [new(assembly, default, bodies.Length == 0 ? null : Detail(bodies))]);

    // Another assembly has a static constructor 3 and a method 4.
    private static string? Find(AssemblyInputs[] last, AssemblyInputs[] now) => new LostStaticConstructorObstacleFinder().Find(new(EmissionFixtures.Options, null!, null!,
        StageFixtures.Inputs with
        {
            Previous = new([.. last])
            {
                Contributions = new Dictionary<string, MethodContributionRecord>
                {
                    ["C::Read"] = new("App", 1, default),
                    ["C::.cctor"] = new("App", 2, default),
                    ["A::.cctor"] = new("Other", 3, default),
                    ["A::Read"] = new("Other", 4, default),
                }.ToFrozenDictionary(StringComparer.Ordinal),
            },
            Current = new([.. now]),
        }), EditedMethodFixtures.Metadata());

    private static AssemblyInputDetail Detail(params int[] bodies) => new(default, bodies.ToFrozenDictionary(static token => token, static _ => default(InputFingerprint)));
}
