// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Warnings;

namespace NetWasm.Compiler.Tests.Pipeline.Warnings;

public sealed class GenericRecursionFinderTests
{
    // Methods the cutoff stopped, by definition and by instance, one of them twice; the last method is an ordinary one.
    private static ReachableProgram Marked() => ReportedPrograms.Of(
        body => body with { GenericRecursion = new("Unit.B()", "cut") },
        body => body with { GenericRecursion = new("Unit.A()", "cut") },
        body => body with { GenericRecursion = new("Unit.B()", "cut") },
        body => body);

    [Fact]
    public void WarnsOnceForEachMethodTheCutoffStoppedInNameOrder()
    {
        var warnings = ProgramWarningFinders.Find(new GenericRecursionFinder(), Marked());

        Assert.Collection(warnings.Select(static warning => warning.Text),
            message => Assert.StartsWith("Generic expansion to 'Unit.A()' was aborted due to generic recursion.", message),
            message => Assert.StartsWith("Generic expansion to 'Unit.B()' was aborted due to generic recursion.", message));
    }
}
