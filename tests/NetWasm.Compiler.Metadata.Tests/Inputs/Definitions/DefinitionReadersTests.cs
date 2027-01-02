// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Metadata.Assemblies.Types;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata.Inputs.Definitions;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Inputs.Definitions;

// What the assigner's readers say of definitions no compile gives them: rows that are none, and generated names whose method no
// body tells.
public sealed class DefinitionReadersTests
{
    private const string Source = """
        public class Program
        {
            public System.Func<int> First(int value) => () => value;
            public System.Func<int> Second() => static () => 2;
        }
        """;

    private static readonly SignatureContentWriter Signatures = new();
    private static readonly EntityFingerprinterFactory Entities = new(Signatures);

    [Fact]
    public void ARowThatIsNoDefinitionIsRejected()
    {
        using var compiled = CompiledAssembly.Of(Source);
        var parameter = MetadataTokens.ParameterHandle(1);
        var namer = Namer(compiled);

        Assert.Throws<ArgumentException>("definition", () => new DefinitionNameReader().Read(compiled.Reader, parameter));
        Assert.Throws<ArgumentException>("definition", () => namer.Name(parameter));
        Assert.Throws<ArgumentNullException>("extensions", () => new DefinitionShapeFingerprinter(new ValueTypeBaseChecker(), null!));
        Assert.Throws<ArgumentNullException>("valueTypes", () => new DefinitionShapeFingerprinter(null!, new ExtensionMarkFinder()));
        Assert.Throws<ArgumentException>("definition", () => new DefinitionShapeFingerprinter(new ValueTypeBaseChecker(), new ExtensionMarkFinder()).Fingerprint(compiled.Reader, parameter,
            new ShapeHash(compiled.Reader, Signatures, Entities.Create(compiled.Reader, namer, DefinitionNames.Image))));
    }

    // They are still told apart, by the number the compiler gave them.
    [Fact]
    public void GeneratedNamesOfAnUnknownMethodKeepTheirNumber()
    {
        using var compiled = CompiledAssembly.Of(Source);
        var closure = compiled.Reader.TypeDefinitions.Single(type => Name(compiled, type).StartsWith("<>c__DisplayClass", StringComparison.Ordinal));
        var lambda = compiled.Reader.MethodDefinitions.Single(method =>
            compiled.Reader.GetString(compiled.Reader.GetMethodDefinition(method).Name).StartsWith("<Second>", StringComparison.Ordinal));
        var namer = Namer(compiled);

        Assert.NotEqual(namer.Name(closure), namer.Name(lambda));
        Assert.Equal(namer.Name(closure), Namer(compiled).Name(closure));
        Assert.Equal($"<>c__DisplayClass{MetadataTokens.GetToken(closure)}_0", new GeneratedNameChooser(new GeneratedNameOrdinalRewriter(), new DefinitionNameReader())
            .Choose(compiled.Reader, closure, DefinitionTokens.Image));
    }

    private static IDefinitionNamer Namer(CompiledAssembly compiled) =>
        new IdentityDefinitionNamerFactory(new GeneratedNameOrdinalRewriter(), Signatures, Entities).Create(compiled.Reader, new NoOwners());

    private static string Name(CompiledAssembly compiled, TypeDefinitionHandle type) =>
        compiled.Reader.GetString(compiled.Reader.GetTypeDefinition(type).Name);

    private sealed class NoOwners : IOrdinalOwnerFinder
    {
        public MethodDefinitionHandle Find(TypeDefinitionHandle type, int ordinal) => default;
    }
}
