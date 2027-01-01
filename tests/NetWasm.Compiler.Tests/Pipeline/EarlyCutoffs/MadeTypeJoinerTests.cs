// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class MadeTypeJoinerTests
{
    private static readonly CliTypeIdentity Had = Type("Had"), Listed = Type("Listed"), Made = Type("Made");

    // It is no added type: the last full compile's answers about it hold.
    [Fact]
    public void TheProgramMakesObjectsOfTheTypesToo()
    {
        var plans = Plans(Program() with { AllocatedTypes = [Had], AddedLists = UnitAddedLists.None with { Uninitialized = [Listed] } });

        var joined = new MadeTypeJoiner().Join(plans, [Made]);

        Assert.Equal([Had, Made], joined.Program.AllocatedTypes);
        Assert.Equal([Listed, Made], joined.Program.AddedLists.Uninitialized);
        Assert.Empty(joined.Program.AppendedTypes);
        Assert.Empty(joined.Program.AddedLists.Described);
        Assert.Same(plans.Numbers, joined.Numbers);
    }

    // The last full compile was asked nothing about a type that it made no object of.
    [Fact]
    public void TheTypesHaveNoFinalizer()
    {
        var asked = AppendedLayout.Of(UnitQueryKind.Finalizable, Had.CanonicalName, true);
        var plans = Plans(Program()) with { Layouts = new(new Dictionary<(UnitQueryKind, string), ReadOnlyMemory<byte>> { [(asked.Kind, asked.Key)] = asked.Answer }) };

        var answers = new MadeTypeJoiner().Join(plans, [Made, Listed]).Layouts.Answers;

        Assert.Equal(3, answers.Count);
        Assert.Equal(asked.Answer, answers[(asked.Kind, asked.Key)].ToArray());
        foreach (var type in (CliTypeIdentity[])[Made, Listed])
        {
            Assert.Equal(AppendedLayout.Of(UnitQueryKind.Finalizable, type.CanonicalName, false).Answer, answers[(UnitQueryKind.Finalizable, type.CanonicalName)].ToArray());
        }
    }

    [Fact]
    public void WithoutTypesThePlansAreTheSame()
    {
        var plans = Plans(Program());

        Assert.Same(plans, new MadeTypeJoiner().Join(plans, []));
        Assert.Throws<ArgumentNullException>("plans", () => new MadeTypeJoiner().Join(null!, []));
    }

    private static CliTypeIdentity Type(string name) => CliTypeIdentity.Named(App, "", name, isValueType: true);
}
