// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Tests.Pipeline.Reporters;

public sealed class GenericRecursionReporterTests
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
        var logger = new CompilerTestLogger<GenericRecursionReporter>();

        new GenericRecursionReporter(logger).Report(Marked());

        Assert.Equal(LogLevel.Warning, logger.Level);
        Assert.Collection(logger.Messages,
            message => Assert.StartsWith("Generic expansion to 'Unit.A()' was aborted due to generic recursion.", message),
            message => Assert.StartsWith("Generic expansion to 'Unit.B()' was aborted due to generic recursion.", message));
    }

    [Fact]
    public void ReportsNothingWithoutAWarningLogger() =>
        new GenericRecursionReporter(NullLogger<GenericRecursionReporter>.Instance).Report(Marked());

    [Fact]
    public void NeedsAProgram() =>
        Assert.Throws<ArgumentNullException>(() => new GenericRecursionReporter(new CompilerTestLogger<GenericRecursionReporter>()).Report(null!));
}
