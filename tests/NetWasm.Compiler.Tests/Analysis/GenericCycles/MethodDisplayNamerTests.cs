// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.GenericCycles;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.GenericCycles.CycleFixtures;

namespace NetWasm.Compiler.Tests.Analysis.GenericCycles;

public sealed class MethodDisplayNamerTests
{
    private readonly MethodDisplayNamer _namer = new(new TypeDisplayNamer());

    [Fact]
    public void NamesTheTypeAndArgumentsAsAUserWritesThem()
    {
        var method = Instance(Definition(1, "Add"), Pair(Int, Named("Fixtures", "Id")),
            CliTypeIdentity.SzArray(CliTypeIdentity.Primitive("u1", CliValueKind.I4)), Long);

        Assert.Equal("Fixtures.Pair`2<int,Fixtures.Id>.Add<byte[], long>", _namer.Name(method));
    }

    [Fact]
    public void APrimitiveWithNoOtherNameKeepsItsOwnAndAnArraysBracketsStay()
    {
        var method = Instance(Definition(1, "Run"), CliTypeIdentity.SzArray(
            CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false)));

        Assert.Equal("string[].Run", _namer.Name(method));
    }

    [Fact]
    public void RequiresTheTypeNamer() => Assert.Throws<ArgumentNullException>("types", () => new MethodDisplayNamer(null!));
}
