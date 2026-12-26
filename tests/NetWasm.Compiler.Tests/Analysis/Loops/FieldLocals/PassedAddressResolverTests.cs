// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;

using static FieldLocalsKit;

public sealed class PassedAddressResolverTests
{
    [Fact]
    public void APassedAddressIsKeptReachesTheWholeStructOrStaysAsItIs()
    {
        var (keeps, borrows) = (Method(2), Method(3));
        var resolver = new PassedAddressResolver(new Callees(("M2", 1), ("M3", 0)), new Lifetimes(keeps));

        string Resolve(StructFieldUse use) => $"{resolver.Resolve(use).Kind} {Render(resolver.Resolve(use).Path)}";

        Assert.Equal("Read count", Resolve(new(StructFieldUseKind.Read, 0, Path(Count), 1)));
        Assert.Equal("Kept item", Resolve(new(StructFieldUseKind.Kept, 0, Path(Item), 1)));
        Assert.Equal("Kept segment", Resolve(new(StructFieldUseKind.Passed, 0, Path(Segment), 1, keeps, 1)));
        Assert.Equal("Passed segment", Resolve(new(StructFieldUseKind.Passed, 0, Path(Segment), 1, keeps, 0)));
        Assert.Equal("Passed all", Resolve(new(StructFieldUseKind.Passed, 0, Path(Segment), 1, borrows, 0)));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new PassedAddressResolver(null!, new Lifetimes()));
        Assert.Throws<ArgumentNullException>(() => new PassedAddressResolver(new Callees(), null!));
    }

    private sealed class Callees(params (string, int)[] keepers) : ICalleeKeptAddressReader
    {
        public bool Keeps(MethodInstanceModel callee, int argument) => keepers.Contains((callee.Definition.Name, argument));
    }
}
