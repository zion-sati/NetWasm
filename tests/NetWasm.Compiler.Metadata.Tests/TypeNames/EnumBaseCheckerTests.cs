// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TypeNames;

namespace NetWasm.Compiler.Metadata.Tests.TypeNames;

public sealed class EnumBaseCheckerTests
{
    [Fact]
    public void OnlyATypeNamedSystemEnumIsAnEnumsBase()
    {
        EntityHandle[] enums = [], others = [];
        using var metadata = TypeNameFixture.Read(builder =>
        {
            var scope = MetadataTokens.EntityHandle(1);
            enums = [builder.Define("System", "Enum"), builder.Refer(scope, "System", "Enum")];
            others = [builder.Define("System", "ValueType"), builder.Define("Example", "Enum"), builder.Refer(scope, "System", "ValueType"),
                builder.Refer(scope, "Example", "Enum"), MetadataTokens.TypeSpecificationHandle(1), default(TypeDefinitionHandle)];
        });
        var reader = metadata.GetMetadataReader();

        Assert.All(enums, handle => Assert.True(new EnumBaseChecker().Check(reader, handle)));
        Assert.All(others, handle => Assert.False(new EnumBaseChecker().Check(reader, handle)));
    }

    [Fact]
    public void AReaderIsRequired() => Assert.Throws<ArgumentNullException>("reader", () => new EnumBaseChecker().Check(null!, default));
}
