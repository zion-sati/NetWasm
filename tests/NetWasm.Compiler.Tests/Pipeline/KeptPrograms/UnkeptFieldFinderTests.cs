// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using static NetWasm.Compiler.Tests.Pipeline.KeptPrograms.KeptProgramFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.KeptPrograms;

public sealed class UnkeptFieldFinderTests
{
    private static readonly EntityKey Had = Field(1), New = Field(3);
    private static readonly ReachableProgram Program = Kept((Edited, ["old"])) with { Fields = new[] { Had }.ToProgramSet() };

    // The program's fields are no types or methods.
    [Fact]
    public void OnlyAFieldTheProgramLacksIsOne()
    {
        EntityKey type = new(EditedMethodFixtures.App, 0x02000009), method = new(EditedMethodFixtures.App, 0x06000009);

        Assert.Null(new UnkeptFieldFinder().Find(Program, Naming(Had, type, method)));
        Assert.Equal(New, new UnkeptFieldFinder().Find(Program, Naming(type, Had, New)));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("program", static () => new UnkeptFieldFinder().Find(null!, Naming()));
        Assert.Throws<ArgumentNullException>("analyzed", static () => new UnkeptFieldFinder().Find(Program, null!));
    }

    internal static EntityKey Field(int number) => new(EditedMethodFixtures.App, 0x04000000 + number);

    private static EditedMethods Naming(params EntityKey[] entities)
    {
        var analysis = Analyzed(Edited);
        return EditedMethodFixtures.Edited(analysis with
        {
            Instructions = analysis.Instructions with { Entities = [.. entities.Select(static entity => new ReachabilityEntityReference(CilOperation.LoadStaticField, entity))] },
        });
    }
}
