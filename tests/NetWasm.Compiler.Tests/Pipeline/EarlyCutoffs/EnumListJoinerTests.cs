// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class EnumListJoinerTests
{
    [Fact]
    public void TheListAnswersForTheProgramsEnums()
    {
        var held = new EnumMetadataLayout(new(App, 0x02000077), CliTypeIdentity.Named(App, "", "Held", true), 5, 0, CliTypeIdentity.FromStackKind(CliValueKind.I4), false, false, []);
        var plans = Plans(Program());

        var joined = new EnumListJoiner().Join(plans, AppendedLayout.Of(UnitQueryKind.EnumMetadata, "", ImmutableArray.Create(held)));

        Assert.Equal(5, Assert.Single(Last().With(joined.Layouts).Get<ImmutableArray<EnumMetadataLayout>>(UnitQueryKind.EnumMetadata, "")).TypeId.Value);
        Assert.Same(plans, new EnumListJoiner().Join(plans, null));
        Assert.Throws<ArgumentNullException>("plans", () => new EnumListJoiner().Join(null!, null));
    }
}
