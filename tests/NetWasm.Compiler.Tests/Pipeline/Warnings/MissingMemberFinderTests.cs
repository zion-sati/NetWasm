// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Warnings;

namespace NetWasm.Compiler.Tests.Pipeline.Warnings;

public sealed class MissingMemberFinderTests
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
        var warnings = ProgramWarningFinders.Find(new MissingMemberFinder(), Marked());

        Assert.Collection(warnings.Select(static warning => warning.Text),
            message => Assert.StartsWith("Unit.A() references 'Library.Type', which NetWasm does not have; " +
                "calling it throws TypeLoadException.", message),
            message => Assert.StartsWith("Unit.B() references 'Library.Field', which NetWasm does not have; " +
                "calling it throws MissingFieldException.", message),
            message => Assert.StartsWith("Unit.B() references 'Library.Gone()', which NetWasm does not have; " +
                "calling it throws MissingMethodException.", message));
    }
}
