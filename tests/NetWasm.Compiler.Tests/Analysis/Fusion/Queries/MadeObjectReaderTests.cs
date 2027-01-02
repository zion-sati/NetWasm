// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Fusion.Queries;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Queries;

using static ObjectReplacementFixtures;
using static QueryBodies;

public sealed class MadeObjectReaderTests
{
    [Fact]
    public void EachObjectHasItsPlaceItsLineAndItsClass()
    {
        var body = Lined(new CilBuilder().New(0).Op(CilOperation.Nop).New(1).Return(), 40, 40, 40, 50);

        Assert.Equal([new(0, 40, Pair.CanonicalName), new(3, 50, Pair.CanonicalName)], new MadeObjectReader(new Types()).Read(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>("types", () => new MadeObjectReader(null!));
        Assert.Throws<ArgumentNullException>("body", () => new MadeObjectReader(new Types()).Read(null!));
    }

    private sealed class Types : IReplaceableObjectTypeReader
    {
        public CliTypeIdentity? Read(CilInstruction instruction) => instruction.Operation == CilOperation.NewObject ? Pair : null;
    }
}
