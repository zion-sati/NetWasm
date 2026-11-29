// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeImports;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeImports;

public sealed class NativeImportForwarderBodyBuilderTests
{
    private static readonly AssemblyIdentity Assembly = new("Forwarders");

    // Only a native import's forwarder has a forwarder's body: any other method is the caller's error.
    [Fact]
    public void BuildsOnlyAForwardersBody()
    {
        var signature = new MethodSignatureModel(CliTypeIdentity.Primitive("void", CliValueKind.Void), []);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "M", true, signature, 1);
        var method = new MethodInstanceModel(definition, CliTypeIdentity.Named(Assembly, "Fixture", "Owner", false), [], signature);
        var builder = AsBuilder(new NativeImportForwarderBodyBuilder(new NoMethods()));

        Assert.Throws<ArgumentNullException>(() => new NativeImportForwarderBodyBuilder(null!));
        Assert.Throws<ArgumentNullException>(() => builder.Build(null!));
        Assert.Equal("forwarder", Assert.Throws<ArgumentException>(() => builder.Build(method)).ParamName);
    }

    private static INativeImportForwarderBodyBuilder AsBuilder(INativeImportForwarderBodyBuilder builder) => builder;

    private sealed class NoMethods : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => throw new KeyNotFoundException(key.ToString());
    }
}
