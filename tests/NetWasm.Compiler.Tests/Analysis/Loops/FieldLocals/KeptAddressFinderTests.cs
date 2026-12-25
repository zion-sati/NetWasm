// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;

using static FieldLocalsKit;

public sealed class KeptAddressFinderTests
{
    [Fact]
    public void KeptAddressesAreTheUsesOwnAndTheirCallees()
    {
        var callee = Method(2);
        var finder = new KeptAddressFinder(new Callees(("M2", 1)));

        var kept = finder.Find(
        [
            new(StructFieldUseKind.Read, 0, Path(Count), 1),
            new(StructFieldUseKind.Written, 0, Path(Wide), 2),
            new(StructFieldUseKind.Kept, 0, Path(Item), 3),
            new(StructFieldUseKind.Passed, 0, Path(Segment), 4, callee, 1),
            new(StructFieldUseKind.Passed, 0, Path(Segment), 5, callee, 0),
        ]);

        Assert.Equal([3, 4], kept);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new KeptAddressFinder(null!));
        Assert.Throws<ArgumentNullException>(() => new KeptAddressFinder(new Callees()).Find(null!));
    }

    private sealed class Callees(params (string, int)[] keepers) : ICalleeKeptAddressReader
    {
        public bool Keeps(MethodInstanceModel callee, int argument) => keepers.Contains((callee.Definition.Name, argument));
    }
}
