// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Warnings;

namespace NetWasm.Compiler.Tests.Pipeline.Warnings;

public sealed class UndefinedUnsafeAccessorFinderTests
{
    // Undefined accessors by definition and by instance, one of them twice; the last method is an ordinary one.
    private static ReachableProgram Marked() => ReportedPrograms.Of(
        body => body with { UndefinedAccessor = new("Unit.B()", "it reads past the object") },
        body => body with { UndefinedAccessor = new("Unit.A()", "its receiver is a ref") },
        body => body with { UndefinedAccessor = new("Unit.B()", "it reads past the object") },
        body => body);

    [Fact]
    public void WarnsOnceForEachUndefinedAccessorInNameOrder()
    {
        var warnings = ProgramWarningFinders.Find(new UndefinedUnsafeAccessorFinder(), Marked());

        Assert.Collection(warnings.Select(static warning => warning.Text),
            message => Assert.StartsWith(
                "UnsafeAccessor Unit.A() has no defined result on .NET: its receiver is a ref. Calling it throws", message),
            message => Assert.StartsWith(
                "UnsafeAccessor Unit.B() has no defined result on .NET: it reads past the object. Calling it throws", message));
    }
}
