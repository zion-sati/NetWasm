// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.CompositeFormats;
using NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;
using NetWasm.Compiler.Analysis.TypeNames;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Analysis.Reachability.ImportReading;
using Xunit;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats.ConstantFormats;

// The CoreLib methods a rewritten format call or a printed type names.
public sealed class FormatResolverTests
{
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Long = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    private static readonly CliTypeIdentity Str =
        CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Provider = ImportFixtures.Named("System", "IFormatProvider");

    private readonly Instances _instances = new();
    private readonly Symbols _symbols = new();

    [Fact]
    public void TheStringFormatIsTheOneOfItsArity()
    {
        var repository = new Repository(Method(1, "Format", 1, Str), Method(2, "Format", 2, Str), Method(3, "Other", 2, Str));
        var resolver = new StringFormatResolver(repository.Finder, repository, _instances, _symbols);

        var first = resolver.Resolve([Str, Str]);
        var second = resolver.Resolve([Str, Str]);

        Assert.Equal((2, 2), (first.Definition.Key.MetadataToken, second.Definition.Key.MetadataToken));
        Assert.Equal(["System.Text.StringCompositeFormat"], repository.Finder.Asked);
        Assert.Equal([Str, Str], _instances.Contexts[0]!.Value.MethodArguments.AsEnumerable());
    }

    [Fact]
    public void TheIntegerTextIsTheOneTakingIt()
    {
        var repository = new Repository(Method(1, "Text", 0, Int), Method(2, "Text", 0, Long), Method(3, "Format", 0, Long));
        var resolver = new IntegerTextResolver(repository.Finder, repository, _instances, _symbols);

        var first = resolver.Resolve(Long);
        var second = resolver.Resolve(Long);

        Assert.Same(first, second);
        Assert.Equal(2, first.Definition.Key.MetadataToken);
        Assert.Throws<CompilerException>(() => resolver.Resolve(Str));
    }

    [Theory]
    [InlineData(false, false, 1)]
    [InlineData(true, false, 2)]
    [InlineData(false, true, 3)]
    [InlineData(true, true, 4)]
    public void TheTypedFormatFollowsTheProviderAndTheBuilder(bool provider, bool builder, int token)
    {
        var repository = new Repository(Method(1, "Format", 2, Str), Method(2, "Format", 2, Provider),
            Method(3, "AppendFormat", 2, Str, Str), Method(4, "AppendFormat", 2, Str, Provider));
        var resolver = new TypedFormatResolver(repository.Finder, repository, _instances, _symbols);
        var call = new CompositeFormatCall(1, provider, Builder: builder);

        var first = resolver.Resolve(call, [Str, Str]);
        var second = resolver.Resolve(call, [Str, Str]);

        Assert.Equal((token, token), (first.Definition.Key.MetadataToken, second.Definition.Key.MetadataToken));
        Assert.Single(repository.Finder.Asked);
    }

    [Fact]
    public void AKnownTypesTextIsChosenForThatType()
    {
        var repository = new Repository(Method(1, "Other", 1, Str), Method(2, "Choose", 1, Str));
        var resolver = new KnownTypeTextResolver(repository.Finder, repository, _instances, _symbols);

        Assert.Equal(2, resolver.Resolve(Provider).Definition.Key.MetadataToken);
        Assert.Equal(["System.Text.KnownTypeText"], repository.Finder.Asked);
        Assert.Equal([Provider], _instances.Contexts[0]!.Value.MethodArguments.AsEnumerable());
        Assert.Throws<ArgumentNullException>(() => resolver.Resolve(null!));
    }

    [Theory]
    [InlineData("types")]
    [InlineData("methods")]
    [InlineData("instances")]
    [InlineData("symbols")]
    public void CollaboratorsAreRequired(string missing)
    {
        var repository = new Repository();
        ITypeFinder types = missing == "types" ? null! : repository.Finder;
        IMethodRepository methods = missing == "methods" ? null! : repository;
        IMethodInstanceResolver instances = missing == "instances" ? null! : _instances;
        ISymbolFormatter symbols = missing == "symbols" ? null! : _symbols;
        Func<object>[] constructions =
        [
            () => new StringFormatResolver(types, methods, instances, symbols),
            () => new KnownTypeTextResolver(types, methods, instances, symbols),
            () => new IntegerTextResolver(types, methods, instances, symbols),
            () => new TypedFormatResolver(types, methods, instances, symbols),
        ];
        foreach (var construct in constructions)
        {
            Assert.Equal(missing, Assert.Throws<ArgumentNullException>(construct).ParamName);
        }
    }

    private static MethodDefinitionModel Method(int token, string name, int arity, params CliTypeIdentity[] parameters) =>
        ImportFixtures.Method(token, name, MethodSignatureModel.Create(Str, parameters)) with { GenericArity = arity };

    private sealed class Finder(MethodDefinitionModel[] methods) : ITypeFinder
    {
        public List<string> Asked { get; } = [];

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Asked.Add(fullName);
            return ImportFixtures.Type(100, "System.Text", "Helper", [.. methods.Select(method => method.Key)]);
        }
    }

    private sealed class Repository(params MethodDefinitionModel[] methods) : IMethodRepository
    {
        private Finder? _finder;

        public Finder Finder => _finder ??= new(methods);

        public MethodDefinitionModel GetMethod(EntityKey key) => Array.Find(methods, method => method.Key == key)!;
    }

    private sealed class Instances : IMethodInstanceResolver
    {
        public List<CliGenericContext?> Contexts { get; } = [];

        public MethodInstanceModel ResolveMethodInstance(AssemblyIdentity source, int metadataToken,
            string methodDisplayName, int ilOffset, CliGenericContext? genericContext = null)
        {
            Contexts.Add(genericContext);
            return ImportFixtures.Instance(ImportFixtures.Method(
                metadataToken, methodDisplayName, MethodSignatureModel.Create(CliValueKind.Void)));
        }
    }

    private sealed class Symbols : ISymbolFormatter
    {
        public string Format(EntityKey key) => key.MetadataToken.ToString(System.Globalization.CultureInfo.InvariantCulture);

        public string Format(MethodDefinitionModel method) => method.Name;
    }
}
