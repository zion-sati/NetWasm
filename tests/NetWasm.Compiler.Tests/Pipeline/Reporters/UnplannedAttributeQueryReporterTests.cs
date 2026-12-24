// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Tests.Pipeline.Reporters;

public sealed class UnplannedAttributeQueryReporterTests
{
    // One query found twice, and two at one method.
    private static ReachableProgram Marked() => ReportedPrograms.Of(body => body) with
    {
        UnplannedAttributeQueries =
        [
            new("Unit.B()", 9, "asks for every attribute", "the type is open", "the call throws", "Name the type."),
            new("Unit.B()", 4, "reads [Two]", "the member is a value", "the call throws", "Name the member."),
            new("Unit.B()", 4, "reads [One]", "the member is a value", "the call throws", "Name the member."),
            new("Unit.A()", 20, "reads [One]", "the type is open", "the call throws", "Name the type."),
            new("Unit.B()", 4, "reads [One]", "the member is a value", "the call throws", "Name the member."),
        ],
    };

    [Fact]
    public void WarnsOnceForEachQueryInMethodThenOffsetThenQueryOrder()
    {
        var logger = new CompilerTestLogger<UnplannedAttributeQueryReporter>();

        new UnplannedAttributeQueryReporter(logger).Report(Marked());

        Assert.Equal(LogLevel.Warning, logger.Level);
        Assert.Equal(
            [
                "Unit.A() reads [One], which NetWasm cannot answer at compile time (the type is open); the call throws. " +
                    "Name the type.",
                "Unit.B() reads [One], which NetWasm cannot answer at compile time (the member is a value); the call throws. " +
                    "Name the member.",
                "Unit.B() reads [Two], which NetWasm cannot answer at compile time (the member is a value); the call throws. " +
                    "Name the member.",
                "Unit.B() asks for every attribute, which NetWasm cannot answer at compile time (the type is open); " +
                    "the call throws. Name the type.",
            ],
            logger.Messages);
    }

    [Fact]
    public void ReportsNothingWithoutAWarningLogger() =>
        new UnplannedAttributeQueryReporter(NullLogger<UnplannedAttributeQueryReporter>.Instance).Report(Marked());

    [Fact]
    public void NeedsAProgram() =>
        Assert.Throws<ArgumentNullException>(() => new UnplannedAttributeQueryReporter(new CompilerTestLogger<UnplannedAttributeQueryReporter>()).Report(null!));
}
