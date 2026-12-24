// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Tests.Symbols;

public sealed class RuntimeTypeNameReaderTests
{
    private readonly RuntimeTypeNameReader _reader = new();

    [Theory]
    [InlineData("Fixtures", "Sample", "Sample", "Fixtures")]
    [InlineData("Fixtures", "Box`1", "Box`1", "Fixtures")]
    [InlineData("Fixtures", "Outer+Middle+Inner", "Inner", "Fixtures")]
    [InlineData("", "Global", "Global", null)]
    public void ANestedTypeHasItsOwnNameAndTheGlobalNamespaceIsNone(string @namespace, string metadataName, string name, string? expected) =>
        Assert.Equal((name, expected), _reader.Read(
            new TypeDefinitionModel(new EntityKey(new("type-facts"), 1), @namespace, metadataName, IsValueType: false, [], [])));

    [Fact]
    public void RejectsAMissingDefinition() => Assert.Throws<ArgumentNullException>(() => _reader.Read(null!));
}
