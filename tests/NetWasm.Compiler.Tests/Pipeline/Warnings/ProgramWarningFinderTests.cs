// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Warnings;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Tests.Pipeline.Warnings;

// What holds for every kind of warning.
public sealed class ProgramWarningFinderTests
{
    private static readonly IProgramWarningFinder[] Finders = Create();

    [Fact]
    public void TheBuildPrintsTheKindsInThisOrder() => Assert.Equal(
        [
            typeof(UnlinkedNativeImportFinder), typeof(MissingMemberFinder), typeof(JavaScriptHostRequirementFinder),
            typeof(UnplannedAttributeQueryWarningFinder), typeof(GenericRecursionFinder), typeof(UndefinedUnsafeAccessorFinder),
            typeof(UntypedDelegateMarshallingFinder),
        ],
        Finders.Select(static finder => finder.GetType()));

    [Fact]
    public void AnOrdinaryMethodHasNoWarning() =>
        Assert.All(Finders, static finder => Assert.Empty(ProgramWarningFinders.Find(finder, ReportedPrograms.Of(static body => body, static body => body))));

    [Fact]
    public void EachNeedsAProgramItsSymbolsAndItsPreparation() => Assert.All(Finders, static finder =>
    {
        Assert.Throws<ArgumentNullException>("program", () => finder.Find(null!, ValidationTestData.Symbols(), EditedMethodFixtures.Preparation()));
        Assert.Throws<ArgumentNullException>("symbols", () => finder.Find(ValidationTestData.Program(), null!, EditedMethodFixtures.Preparation()));
        Assert.Throws<ArgumentNullException>("preparation", () => finder.Find(ValidationTestData.Program(), ValidationTestData.Symbols(), null!));
    });

    private static IProgramWarningFinder[] Create()
    {
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        return [.. services.GetServices<IProgramWarningFinder>()];
    }
}
