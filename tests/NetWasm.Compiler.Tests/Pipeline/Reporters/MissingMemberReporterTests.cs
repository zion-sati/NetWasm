// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Tests.Pipeline.Reporters;

public sealed class MissingMemberReporterTests
{
    // Members the program lacks, named by a definition and by instances, one of them twice at different places; the last
    // method is an ordinary one.
    private static ReachableProgram Marked() => ReportedPrograms.Of(
        body => body with { MissingMember = new(MissingMemberKind.Method, "Library.Gone()", "Unit.B()", 1, "missing") },
        body => body with { MissingMember = new(MissingMemberKind.Method, "Library.Gone()", "Unit.B()", 9, "missing") },
        body => body with { MissingMember = new(MissingMemberKind.Field, "Library.Field", "Unit.B()", 4, "missing") },
        body => body with { MissingMember = new(MissingMemberKind.Type, "Library.Type", "Unit.A()", 2, "missing") },
        body => body);

    [Fact]
    public void WarnsOnceForEachMemberAMethodNamesInMethodThenMemberOrder()
    {
        var logger = new CompilerTestLogger<MissingMemberReporter>();

        new MissingMemberReporter(logger).Report(Marked());

        Assert.Equal(LogLevel.Warning, logger.Level);
        Assert.Collection(logger.Messages,
            message => Assert.StartsWith("Unit.A() references 'Library.Type', which NetWasm does not have; " +
                "calling it throws TypeLoadException.", message),
            message => Assert.StartsWith("Unit.B() references 'Library.Field', which NetWasm does not have; " +
                "calling it throws MissingFieldException.", message),
            message => Assert.StartsWith("Unit.B() references 'Library.Gone()', which NetWasm does not have; " +
                "calling it throws MissingMethodException.", message));
    }

    [Fact]
    public void ReportsNothingWithoutAWarningLogger() =>
        new MissingMemberReporter(NullLogger<MissingMemberReporter>.Instance).Report(Marked());

    [Fact]
    public void NeedsAProgram() =>
        Assert.Throws<ArgumentNullException>(() => new MissingMemberReporter(new CompilerTestLogger<MissingMemberReporter>()).Report(null!));
}
