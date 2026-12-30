// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Units;

public sealed class ValueTypeEqualityFieldRecordTests
{
    private static readonly CliTypeIdentity Unit = CliTypeIdentity.Named(App, "", "Unit", true);
    private static readonly MethodDefinitionModel Definition = new(new(App, 0x06000001), new(App, 0x02000001), "Asks", true,
        MethodSignatureModel.Create(CliValueKind.I4), 0);
    private static readonly MethodInstanceModel Asks = new(Definition, Unit, [], Definition.Signature);
    private static readonly ImmutableArray<ValueTypeEqualityField> Fields = [new(4, Unit), new(8, Unit) { Method = Asks }];

    // Its offset, its type and the method that is asked each tell one answer from another.
    [Fact]
    public void AnAnswerTellsEveryFieldApart()
    {
        ImmutableArray<ImmutableArray<ValueTypeEqualityField>> answers =
        [
            Fields, [Fields[0]], [new(0, Unit), Fields[1]], [new(4, CliTypeIdentity.FromStackKind(CliValueKind.I4)), Fields[1]],
            [Fields[0], new(8, Unit)],
        ];

        Assert.Equal(answers.Length, answers.Select(fields => Recorded(fields, StructComparison.Equality).Answer).Distinct().Count());
        Assert.Equal(Recorded(Fields, StructComparison.Equality).Answer, Recorded([.. Fields], StructComparison.Equality).Answer);
    }

    [Theory]
    [InlineData(StructComparison.Equality, nameof(UnitQueryKind.StructEquality))]
    [InlineData(StructComparison.HashCode, nameof(UnitQueryKind.StructHashCode))]
    public void AReplayAnswersAsTheLastCompileDid(StructComparison comparison, string kind)
    {
        var recorded = Recorded(Fields, comparison);

        Assert.Equal((kind, Unit.CanonicalName), (recorded.Kind.ToString(), recorded.Key));
        Assert.Equal(Fields, new ReplayValueTypeEqualityFieldPlanner(Last((recorded.Kind, Unit.CanonicalName, Fields)), new Planned([])).Plan(Unit, comparison));
        // The other comparison of it, and another struct, no unit asked about.
        Assert.Equal([Fields[0]], new ReplayValueTypeEqualityFieldPlanner(Last((recorded.Kind, Unit.CanonicalName, Fields)), new Planned([Fields[0]])).Plan(Unit, 1 - comparison));
        Assert.Equal([Fields[0]], new ReplayValueTypeEqualityFieldPlanner(Last(), new Planned([Fields[0]])).Plan(Unit, comparison));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var log = new UnitDependencyLog();
        Assert.Throws<ArgumentNullException>(() => new RecordingValueTypeEqualityFieldPlanner(null!, log));
        Assert.Throws<ArgumentNullException>(() => new RecordingValueTypeEqualityFieldPlanner(new Planned(Fields), null!));
        Assert.Throws<ArgumentNullException>(() =>
            new RecordingValueTypeEqualityFieldPlanner(new Planned(Fields), log).Plan(null!, StructComparison.Equality));
        Assert.Throws<ArgumentNullException>(() => new ReplayValueTypeEqualityFieldPlanner(null!, new Planned(Fields)));
        Assert.Throws<ArgumentNullException>(() => new ReplayValueTypeEqualityFieldPlanner(Last(), null!));
        Assert.Throws<ArgumentNullException>(() => new ReplayValueTypeEqualityFieldPlanner(Last(), new Planned(Fields)).Plan(null!, StructComparison.Equality));
    }

    private static UnitDependency Recorded(ImmutableArray<ValueTypeEqualityField> fields, StructComparison comparison)
    {
        var log = new UnitDependencyLog();
        log.Begin();
        Assert.Equal(fields, new RecordingValueTypeEqualityFieldPlanner(new Planned(fields), log).Plan(Unit, comparison));
        _ = log.End();
        return Assert.Single(log.Answers);
    }

    private sealed class Planned(ImmutableArray<ValueTypeEqualityField> fields) : IValueTypeEqualityFieldPlanner
    {
        public ImmutableArray<ValueTypeEqualityField> Plan(CliTypeIdentity type, StructComparison comparison) => fields;
    }
}
