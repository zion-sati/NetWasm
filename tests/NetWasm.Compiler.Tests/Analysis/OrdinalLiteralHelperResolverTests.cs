// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis;

// The comparisons with a literal are the served type's static OrdinalLiteral methods (String's or MemoryExtensions'),
// found once each; a core library without exactly one of a name fails the build, naming the type.
public sealed class OrdinalLiteralHelperResolverTests
{
    private static readonly AssemblyIdentity Core = new("NetWasm.CoreLib");
    private static readonly EntityKey StringType = new(Core, 0x02000001);

    [Fact]
    public void FindsTheStaticHelperByWidthOnce()
    {
        var metadata = new Metadata(("OrdinalLiteral8", false), ("OrdinalLiteral8", true), ("OrdinalLiteral16", true));
        var resolver = new OrdinalLiteralHelperResolver(metadata, metadata, metadata, metadata, "System.MemoryExtensions");

        var first = resolver.Resolve(8);

        Assert.Same(first, resolver.Resolve(8));
        Assert.Equal(0x06000002, first.Definition.Key.MetadataToken);
        Assert.Equal(1, metadata.Resolutions);
        Assert.Equal(["System.MemoryExtensions"], metadata.Found);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void AMissingOrRepeatedHelperFailsTheBuild(int copies)
    {
        var metadata = new Metadata([("OrdinalLiteral4", true), .. Enumerable.Repeat(("OrdinalLiteral8", true), copies)]);

        var error = Assert.Throws<CompilerException>(() =>
            new OrdinalLiteralHelperResolver(metadata, metadata, metadata, metadata, "System.String").Resolve(8));

        Assert.Equal(DiagnosticCode.RuntimeContract, error.Diagnostic.Code);
        Assert.Contains("System.String must define exactly one 'OrdinalLiteral8'", error.Diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var metadata = new Metadata();
        const string type = "System.String";
        Assert.Throws<ArgumentNullException>(() => new OrdinalLiteralHelperResolver(null!, metadata, metadata, metadata, type));
        Assert.Throws<ArgumentNullException>(() => new OrdinalLiteralHelperResolver(metadata, null!, metadata, metadata, type));
        Assert.Throws<ArgumentNullException>(() => new OrdinalLiteralHelperResolver(metadata, metadata, null!, metadata, type));
        Assert.Throws<ArgumentNullException>(() => new OrdinalLiteralHelperResolver(metadata, metadata, metadata, null!, type));
        Assert.Throws<ArgumentNullException>(() => new OrdinalLiteralHelperResolver(metadata, metadata, metadata, metadata, null!));
    }

    // A type of any name with the named methods, numbered from 0x06000001; the resolver hands back each definition it is
    // asked for.
    private sealed class Metadata(params (string Name, bool IsStatic)[] methods)
        : ITypeFinder, IMethodRepository, IMethodInstanceResolver, ISymbolFormatter
    {
        private readonly Dictionary<EntityKey, MethodDefinitionModel> _methods = methods
            .Select((method, index) => new MethodDefinitionModel(new EntityKey(Core, 0x06000001 + index), StringType, method.Name,
                method.IsStatic, MethodSignatureModel.Create(CliValueKind.I4), 0))
            .ToDictionary(static method => method.Key);

        internal int Resolutions { get; private set; }

        internal List<string> Found { get; } = [];

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Found.Add(fullName);
            return new(StringType, "System", fullName["System.".Length..], false, [], [.. _methods.Keys]);
        }

        public MethodDefinitionModel GetMethod(EntityKey key) => _methods[key];

        public MethodInstanceModel ResolveMethodInstance(AssemblyIdentity source, int metadataToken, string methodDisplayName,
            int ilOffset, CliGenericContext? genericContext = null)
        {
            Resolutions++;
            var definition = _methods[new EntityKey(source, metadataToken)];
            return new(definition, CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false), [],
                definition.Signature);
        }

        public string Format(EntityKey key) => key.ToString();

        public string Format(MethodDefinitionModel method) => method.Name;
    }
}
