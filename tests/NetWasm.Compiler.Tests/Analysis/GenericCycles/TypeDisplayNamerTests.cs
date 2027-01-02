// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.GenericCycles;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.GenericCycles;

public sealed class TypeDisplayNamerTests
{
    private readonly TypeDisplayNamer _namer = new();

    [Theory]
    [InlineData("i4", "int[]")]
    [InlineData("u1", "byte[]")]
    [InlineData("string", "string[]")]
    public void PrimitivesHaveCSharpsNamesAndAnArraysBracketsStay(string primitive, string name)
    {
        Assert.Equal(name, _namer.Name(CliTypeIdentity.SzArray(CliTypeIdentity.Primitive(primitive, CliValueKind.I4))));
    }

    [Fact]
    public void ATypesAssemblyIsLeftOut()
    {
        Assert.Equal("Fixtures.Id", _namer.Name(CliTypeIdentity.Named(new AssemblyIdentity("App"), "Fixtures", "Id", false)));
        Assert.Throws<ArgumentNullException>("type", () => _namer.Name(null!));
    }
}
