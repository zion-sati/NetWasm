// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests;

public sealed class JavaScriptConversionResolverTests
{
    private readonly Conversions _conversions = new();

    [Fact]
    public void FindsEachConversionByNameOnce()
    {
        var resolver = Resolver();

        var first = resolver.Resolve("ToDate");
        var second = resolver.Resolve("FromDate");

        Assert.Equal(("ToDate", "FromDate"), (first.Definition.Name, second.Definition.Name));
        Assert.Same(first, resolver.Resolve("ToDate"));
        Assert.Equal(["System.Runtime.InteropServices.JavaScript.JSMarshal"], _conversions.Found);
        Assert.Equal(["JSMarshal.ToDate", "JSMarshal.FromDate"], _conversions.Resolved);
    }

    [Fact]
    public void AConversionTheCoreLibraryLacksIsAnError() =>
        Assert.Throws<InvalidOperationException>(() => Resolver().Resolve("Missing"));

    private JavaScriptConversionResolver Resolver() => new(_conversions, _conversions, _conversions, _conversions);

    // The core library's JSMarshal, with two conversions.
    private sealed class Conversions : ITypeFinder, IMethodRepository, IMethodInstanceResolver, ISymbolFormatter
    {
        private static readonly AssemblyIdentity Assembly = new("CoreLib");

        public List<string> Found { get; } = [];

        public List<string> Resolved { get; } = [];

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Found.Add(fullName);
            return new(new EntityKey(Assembly, 0x02000001), "", "JSMarshal", false, [],
                [new EntityKey(Assembly, 0x06000001), new EntityKey(Assembly, 0x06000002)]);
        }

        public MethodDefinitionModel GetMethod(EntityKey key) => new(key, new EntityKey(Assembly, 0x02000001),
            key.MetadataToken == 0x06000001 ? "ToDate" : "FromDate", true, MethodSignatureModel.Create(CliValueKind.Void), 1);

        public MethodInstanceModel ResolveMethodInstance(AssemblyIdentity source, int metadataToken, string methodDisplayName,
            int ilOffset, CliGenericContext? genericContext = null)
        {
            Assert.Equal((Assembly, 0), (source, ilOffset));
            Resolved.Add(methodDisplayName);
            var method = GetMethod(new EntityKey(source, metadataToken));
            return new(method, CliTypeIdentity.Named(Assembly, "", "JSMarshal", false), [], method.Signature);
        }

        public string Format(EntityKey key) => throw new NotSupportedException();

        public string Format(MethodDefinitionModel method) => $"JSMarshal.{method.Name}";
    }
}
