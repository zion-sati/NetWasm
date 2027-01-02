// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

public sealed class CreatingMethodFinderTests
{
    private static readonly CliTypeIdentity Second = CliTypeIdentity.Named(Assembly, "Fixture", "Second", false);

    // A newobj of a constructor is that constructor's, and a method that creates nothing itself is not one.
    [Fact]
    public void AMethodIsFoundWithEachTypeItCreatesOnce()
    {
        var creating = Body(Method(1), [Create(Owner), Pop(), Create(Second), Pop(), New(Second), Pop(), Create(Owner), Ret()]);
        var constructing = Body(Method(2), [New(Owner), Ret()]);

        var found = Assert.Single(new CreatingMethodFinder().Find([constructing, creating]));

        Assert.Same(creating, found.Method);
        Assert.Equal([Owner, Second], found.Types);
    }

    [Fact]
    public void AMissingArgumentFails() => Assert.Throws<ArgumentNullException>(() => new CreatingMethodFinder().Find(null!));
}
