// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

namespace NetWasm.Compiler.Metadata.Tests;

// The throwing body is built only for a [JSImport] of NetWasm's own that no JavaScript host binds; bound imports and
// managed methods never come here.
public sealed class UnboundJSImportBodyBuilderTests
{
    [Fact]
    public void OnlyAnUnboundJavaScriptImportGetsAThrowingBody()
    {
        var builder = new UnboundJSImportBodyBuilder(null!, null!, null!);
        var method = new MethodInstanceModel(
            MetadataActorTestData.Method,
            CliTypeIdentity.FromDefinition(MetadataActorTestData.Type),
            [],
            MetadataActorTestData.Method.Signature);

        Assert.Throws<ArgumentNullException>("method", () => builder.Build(null!));
        Assert.Throws<ArgumentException>("method", () => builder.Build(method));
    }
}
