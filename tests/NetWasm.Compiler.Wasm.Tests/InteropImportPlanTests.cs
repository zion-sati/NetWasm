// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Planning;
using static NetWasm.Compiler.Wasm.Tests.InteropImportFixtures;

namespace NetWasm.Compiler.Wasm.Tests;

// What the plan answers: the function that offers an export's failure, and the conversions into and out of managed
// code a reachable boundary uses.
public sealed class InteropImportPlanTests
{
    private static readonly CliTypeIdentity DateTimeType =
        CliTypeIdentity.Named(EmitterTestSupport.Assembly, "System", "DateTime", isValueType: true, CliValueKind.ValueType);

    [Fact]
    public void WithoutAnExportFailureOfferOrTheNeedForOneThereIsNone() =>
        Assert.Null(Plan().ExportFailure);

    [Fact]
    public void AReachedExportFailureOfferIsItsFunction() =>
        Assert.Equal(17, Plan(("OfferExportFailure", 17)).ExportFailure);

    [Fact]
    public void AReachedOfferIsAnsweredEvenWhereNoneIsRequired() =>
        Assert.Equal(17, (Plan(("OfferExportFailure", 17)) with { RequiresExportFailure = false }).ExportFailure);

    [Fact]
    public void AProgramThatBuildsJavaScriptErrorsMustHaveReachedTheOffer()
    {
        var plan = Plan() with { RequiresExportFailure = true };

        var failure = Assert.Throws<InvalidOperationException>(() => plan.ExportFailure);

        Assert.Contains("no export failure offer was reached", failure.Message);
    }

    [Fact]
    public void ADateTakenToJavaScriptUsesTheReachedConversion() =>
        Assert.Equal(21, Plan(("FromDateTime", 21)).FromManaged(DateTimeType));

    [Fact]
    public void ADateBroughtIntoManagedCodeUsesTheReachedConversion() =>
        Assert.Equal(22, Plan(("ToDateTime", 22)).ToManaged(DateTimeType));

    [Fact]
    public void ADirectionNoReachableBoundaryUsesHasNoConversion()
    {
        var plan = Plan(("FromDateTime", 21));

        var failure = Assert.Throws<InvalidOperationException>(() => plan.ToManaged(DateTimeType));

        Assert.Contains($"no reachable JavaScript boundary converts '{DateTimeType.CanonicalName}' that way", failure.Message);
    }

    [Fact]
    public void ATypeThatCrossesAsItIsHasNoConversion() =>
        Assert.Throws<InvalidOperationException>(() => Plan(("FromDateTime", 21)).FromManaged(IntType));

    private static InteropImportPlan Plan(params (string Name, int Function)[] conversions) =>
        new([], OptionalFunctionIndex.Missing, OptionalFunctionIndex.Missing, OptionalFunctionIndex.Missing, OptionalFunctionIndex.Missing)
        {
            Conversions = conversions.ToImmutableDictionary(conversion => conversion.Name, conversion => conversion.Function),
        };
}
