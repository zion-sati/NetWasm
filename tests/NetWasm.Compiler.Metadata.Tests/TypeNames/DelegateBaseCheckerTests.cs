// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Metadata.TypeNames;

namespace NetWasm.Compiler.Metadata.Tests.TypeNames;

public sealed class DelegateBaseCheckerTests
{
    [Fact]
    public void OnlyATypeNamedSystemMulticastDelegateIsADelegatesBase()
    {
        EntityHandle[] delegates = [], others = [];
        using var metadata = TypeNameFixture.Read(builder =>
        {
            var scope = MetadataTokens.EntityHandle(1);
            delegates = [builder.Define("System", "MulticastDelegate"), builder.Refer(scope, "System", "MulticastDelegate")];
            others = [builder.Define("System", "Delegate"), builder.Define("Example", "MulticastDelegate"), builder.Refer(scope, "System", "Object"),
                builder.Refer(scope, "Example", "MulticastDelegate"), MetadataTokens.TypeSpecificationHandle(1), default(TypeDefinitionHandle)];
        });
        var reader = metadata.GetMetadataReader();

        Assert.All(delegates, handle => Assert.True(new DelegateBaseChecker().Check(reader, handle)));
        Assert.All(others, handle => Assert.False(new DelegateBaseChecker().Check(reader, handle)));
    }

    [Fact]
    public void AReaderIsRequired() => Assert.Throws<ArgumentNullException>("reader", () => new DelegateBaseChecker().Check(null!, default));
}
