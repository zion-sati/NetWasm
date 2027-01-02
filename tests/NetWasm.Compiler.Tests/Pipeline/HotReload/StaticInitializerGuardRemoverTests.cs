// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class StaticInitializerGuardRemoverTests
{
    private static readonly EntityKey Constructor = new(new("App"), 0x06000007);

    // Those of the same class: a generic one has a mark for each instantiation. Another assembly's method can have the same token.
    [Fact]
    public void OnlyTheMarksAndChecksOfTheConstructorsTheEditGivesAreGone()
    {
        StaticDataKey[] gone = [Guard(StaticInitializerGuard.KeyFor(Constructor)), Guard("[App]Box`1<primitive:i4>::0x06000007"), Guard("[App]Box`1<[Lib]T>::0x06000007")];
        StaticDataKey[] stay = [Guard(StaticInitializerGuard.KeyFor(Constructor with { MetadataToken = 0x06000008 })), Guard("[App]Box`1<primitive:i4>::0x06000008"),
            Guard("[Lib]Box`1<[App]T>::0x06000007"), Guard("Lib:0x06000007"), new(StaticDataKind.StaticField, StaticInitializerGuard.KeyFor(Constructor))];
        string[] checks = ["static-initializer:[App]Plain::0x06000007", "static-initializer:[App]Box`1<primitive:i4>::0x06000007"];
        string[] others = ["static-initializer:[App]Plain::0x06000008", "static-initializer:[Lib]Plain::0x06000007", "method:[App]Plain::0x06000007"];
        var numbers = new ProgramNumbers
        {
            NextFunction = 40,
            StaticData = Placed([.. gone, .. stay]),
            Functions = checks.Concat(others).ToImmutableDictionary(static name => name, static name => name.Length),
        };

        var left = Remover(Constructor).Remove(numbers, StageFixtures.Inputs, EditedMethodFixtures.Metadata());

        Assert.Equal(stay.ToHashSet(), left.StaticData.Keys.ToHashSet());
        Assert.Equal(others.ToHashSet(), left.Functions.Keys.ToHashSet());
        Assert.Equal(40, left.NextFunction);
    }

    [Fact]
    public void AnEditThatGivesNoneLeavesTheNumbersAsTheyAre()
    {
        var numbers = new ProgramNumbers { StaticData = Placed(Guard(StaticInitializerGuard.KeyFor(Constructor))) };

        Assert.Same(numbers, Remover().Remove(numbers, StageFixtures.Inputs, EditedMethodFixtures.Metadata()));
    }

    [Fact]
    public void NeedsItsCollaboratorAndInputs()
    {
        var (remover, metadata) = (Remover(), EditedMethodFixtures.Metadata());

        Assert.Throws<ArgumentNullException>("constructors", () => new StaticInitializerGuardRemover(null!));
        Assert.Throws<ArgumentNullException>("numbers", () => remover.Remove(null!, StageFixtures.Inputs, metadata));
        Assert.Throws<ArgumentNullException>("inputs", () => remover.Remove(new(), null!, metadata));
        Assert.Throws<ArgumentNullException>("metadata", () => remover.Remove(new(), StageFixtures.Inputs, null!));
    }

    private static StaticDataKey Guard(string name) => new(StaticDataKind.StaticInitializerGuard, name);

    private static ImmutableDictionary<StaticDataKey, StaticDataPlacement> Placed(params StaticDataKey[] keys) =>
        keys.ToImmutableDictionary(static key => key, static _ => new StaticDataPlacement(8, 4));

    private static StaticInitializerGuardRemover Remover(params EntityKey[] given) => new(EmissionFixtures.Fake<IFirstStaticConstructorReader>((_, _) =>
        given.Select(static key => new MethodDefinitionModel(key, new(key.Assembly, 0x02000001), ".cctor", true, MethodSignatureModel.Create(CliValueKind.Void), 0)).ToImmutableArray()));
}
