// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Inlining;

namespace NetWasm.Compiler.Tests.Analysis.AddressLifetimes;

using static InliningShapes;

public sealed class HeldLocalFinderTests
{
    private static readonly CilMethodBody Three = Body([Point, Integer, Other], [I(0, CilOperation.Return)]);

    // Local 0 is read and written in place; what a call does with local 2's address decides.
    [Theory]
    [InlineData(true, new[] { 2 })]
    [InlineData(false, new int[0])]
    public void ALocalIsHeldByWhatKeepsItsAddress(bool keeps, int[] held)
    {
        var uses = new Uses(Use(StructFieldUseKind.Read, 0), Use(StructFieldUseKind.Written, 0), Use(StructFieldUseKind.Passed, 2));

        Assert.Equal(held, new HeldLocalFinder(uses, new Calls(keeps ? StructFieldUseKind.Kept : StructFieldUseKind.Passed)).Find(Three, [2, 0]).Order());
        Assert.Equal([(CilOperation.LoadLocalAddress, 0, Point), (CilOperation.LoadLocalAddress, 2, Other)], uses.Asked);
    }

    [Fact]
    public void WithoutLocalsNothingIsRead()
    {
        var uses = new Uses(Use(StructFieldUseKind.Kept, 0));

        Assert.Empty(new HeldLocalFinder(uses, new Calls(StructFieldUseKind.Kept)).Find(Three, []));
        Assert.Empty(uses.Asked);
    }

    [Fact]
    public void ItNeedsItsInputs()
    {
        var calls = new Calls(StructFieldUseKind.Kept);
        Assert.Throws<ArgumentNullException>("uses", () => new HeldLocalFinder(null!, calls));
        Assert.Throws<ArgumentNullException>("passed", () => new HeldLocalFinder(new Uses(), null!));
        Assert.Throws<ArgumentNullException>("body", () => new HeldLocalFinder(new Uses(), calls).Find(null!, []));
        Assert.Throws<ArgumentNullException>("locals", () => new HeldLocalFinder(new Uses(), calls).Find(Three, null!));
    }

    private static StructFieldUse Use(StructFieldUseKind kind, int local) => new(kind, local, new([]), 0);

    private sealed class Uses(params StructFieldUse[] uses) : IStructFieldUseReader
    {
        public List<(CilOperation Address, int Local, CliTypeIdentity Type)> Asked { get; } = [];

        public ImmutableArray<StructFieldUse> Read(CilMethodBody body, CilOperation address, IReadOnlyDictionary<int, CliTypeIdentity> variables)
        {
            Asked.AddRange(variables.OrderBy(static variable => variable.Key).Select(variable => (address, variable.Key, variable.Value)));
            return [.. uses];
        }
    }

    // Tells what calls do with the addresses passed to them.
    private sealed class Calls(StructFieldUseKind kind) : IPassedAddressResolver
    {
        public StructFieldUse Resolve(StructFieldUse use) => use.Kind == StructFieldUseKind.Passed ? use with { Kind = kind } : use;
    }
}
