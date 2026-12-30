// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AppendedInitializerJoinerTests
{
    [Fact]
    public void WhatUsesTheTypeFindsItsGuardAndItsFunction()
    {
        var plans = Plans(Program());
        plans = plans with { Target = plans.Target with { ModuleData = plans.Target.ModuleData with { StaticInitializerFunctions = new([new("had", 5, 4, 60)], new(70, 6)) } } };
        var added = new AppendedInitializer(new(new(App, 0x06000009)), 11, 12, 104);
        var key = StaticInitializerGuard.KeyFor(added.Constructor.Definition);

        var joined = new AppendedInitializerJoiner().Join(plans, [added]);

        var functions = joined.Target.ModuleData.StaticInitializerFunctions!;
        Assert.Equal([new("had", 5, 4, 60), new(key, 12, 11, 104)], functions.Initializers);
        Assert.Equal(new(70, 6), functions.Failure);
        Assert.True(Last().With(joined.Layouts).Get<bool>(UnitQueryKind.AllocatingMethod, UnitQueryKeys.Of(added.Constructor.Definition)));
        var guard = Last().With(joined.Layouts).Get<UnitLookup<StaticInitializerGuard>>(UnitQueryKind.StaticInitializerGuard, key);
        Assert.True(guard.Found);
        Assert.Equal((104, added.Constructor.Definition), (guard.Value!.Address.Value, guard.Value.Direct!.Value));
    }

    [Fact]
    public void AnInstantiationIsFoundByItsOwnConstructor()
    {
        var plans = Plans(Program());
        plans = plans with { Target = plans.Target with { ModuleData = plans.Target.ModuleData with { StaticInitializerFunctions = new([], new(70, 6)) } } };
        var added = new AppendedInitializer(new(new(App, 0x06000009), "Each<int>::.cctor"), 11, 12, 104);

        var layouts = new AppendedInitializerJoiner().Join(plans, [added]).Layouts;

        var answers = Last().With(layouts);
        Assert.True(answers.Get<bool>(UnitQueryKind.AllocatingConstructedMethod, "Each<int>::.cctor"));
        Assert.False(answers.Holds(UnitQueryKind.AllocatingMethod, UnitQueryKeys.Of(added.Constructor.Definition)));
        var guard = answers.Get<UnitLookup<StaticInitializerGuard>>(UnitQueryKind.StaticInitializerGuard, "Each<int>::.cctor").Value!;
        Assert.Equal((104, null, "Each<int>::.cctor"), (guard.Address.Value, guard.Direct, guard.Constructed));
    }

    [Fact]
    public void PlansWithoutAnyStayTheSame()
    {
        var plans = Plans(Program());

        Assert.Same(plans, new AppendedInitializerJoiner().Join(plans, []));
        Assert.Throws<ArgumentNullException>("plans", () => new AppendedInitializerJoiner().Join(null!, []));
    }
}
