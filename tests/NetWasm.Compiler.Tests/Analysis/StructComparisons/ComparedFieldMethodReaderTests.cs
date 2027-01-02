// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.StructComparisons;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;
using Xunit;

namespace NetWasm.Compiler.Tests.Analysis.StructComparisons;

public sealed class ComparedFieldMethodReaderTests
{
    private static readonly CliTypeIdentity Value = CliTypeIdentity.Named(ExpansionFixtures.Assembly, "Test", "Value", isValueType: true);
    private static readonly MethodInstanceModel Equality = ExpansionFixtures.Instance("FieldEquals", Value, 0x06000001);
    private static readonly MethodInstanceModel Hash = ExpansionFixtures.Instance("FieldHashCode", Value, 0x06000002);

    // The other field's value answers for it.
    [Theory]
    [InlineData(StructComparison.Equality)]
    [InlineData(StructComparison.HashCode)]
    public void AFieldThatAnswersForItselfHasAMethod(StructComparison comparison) =>
        Assert.Equal([comparison == StructComparison.Equality ? Equality : Hash], new ComparedFieldMethodReader(new Fields(), new Fields()).Read(Value, comparison));

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("planner", () => new ComparedFieldMethodReader(null!, new Fields()));
        Assert.Throws<ArgumentNullException>("methods", () => new ComparedFieldMethodReader(new Fields(), null!));
        Assert.Throws<ArgumentNullException>("type", () => new ComparedFieldMethodReader(new Fields(), new Fields()).Read(null!, StructComparison.Equality));
    }

    private sealed class Fields : IStructComparisonPlanner, IStructFieldMethodResolver
    {
        public ImmutableArray<ComparedStructField> Plan(CliTypeIdentity type, StructComparison comparison) =>
            [new([], type, FieldAnswer.Value), new([], type, FieldAnswer.OwnMethod)];

        public MethodInstanceModel Resolve(ComparedStructField field, StructComparison comparison)
        {
            Assert.Equal(FieldAnswer.OwnMethod, field.Answer);
            return comparison == StructComparison.Equality ? Equality : Hash;
        }
    }
}
