// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class HeldTypeObjectFinderTests
{
    private static readonly CliTypeIdentity Shape = Type("Shape"), Asked = Type("Asked"), Unknown = Type("Unknown");

    private static readonly ProgramNumbers Numbers = ProgramNumbers.None with
    {
        StaticData = ProgramNumbers.None.StaticData.Add(new(StaticDataKind.TypeObject, Shape.CanonicalName), new(96, 24)).Add(new(StaticDataKind.TypeObject, Asked.CanonicalName), new(120, 24))
            .Add(new(StaticDataKind.EnumDescriptor, Unknown.CanonicalName), new(144, 24)),
    };

    // One that the last compile answered for stays its answer, and one of a type the edit adds is placed with the type.
    [Fact]
    public void OnlyWhatNoCodeNamedBeforeIsFound()
    {
        var analysis = EditedMethodFixtures.Analysis(EditedMethodFixtures.Method(0x06000001));
        var first = analysis with { Instructions = analysis.Instructions with { RuntimeTypes = [Shape, Asked, Unknown] } };
        var second = analysis with { Instructions = analysis.Instructions with { RuntimeTypes = [Shape] } };
        var last = Last((UnitQueryKind.TypeObjectAddress, Asked.CanonicalName, new UnitLookup<ProgramNumber>(true, new(ProgramNumberKind.TypeObject, 120))));

        var found = Assert.Single(new HeldTypeObjectFinder().Find(Edited(first, second), Numbers, last));

        Assert.Equal((Shape.CanonicalName, new ProgramNumber(ProgramNumberKind.TypeObject, 96)), (found.Key, found.Value));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new HeldTypeObjectFinder();
        Assert.Throws<ArgumentNullException>("analyzed", () => finder.Find(null!, Numbers, Last()));
        Assert.Throws<ArgumentNullException>("numbers", () => finder.Find(Edited(), null!, Last()));
        Assert.Throws<ArgumentNullException>("last", () => finder.Find(Edited(), Numbers, null!));
    }

    private static CliTypeIdentity Type(string name) => CliTypeIdentity.Named(App, "", name, false);
}
