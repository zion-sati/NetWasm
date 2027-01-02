// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Warnings;

namespace NetWasm.Compiler.Tests.Pipeline.Warnings;

public sealed class UnplannedAttributeQueryWarningFinderTests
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
        var warnings = ProgramWarningFinders.Find(new UnplannedAttributeQueryWarningFinder(), Marked());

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
            warnings.Select(static warning => warning.Text));
    }
}
