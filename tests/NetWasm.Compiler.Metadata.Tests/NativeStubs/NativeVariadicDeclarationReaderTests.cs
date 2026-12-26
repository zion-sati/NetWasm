// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.Tests.Assemblies;
using NetWasm.Compiler.Metadata.NativeStubs;

namespace NetWasm.Compiler.Metadata.Tests.NativeStubs;

public sealed class NativeVariadicDeclarationReaderTests
{
    private const string Source = """
        using System.Runtime.InteropServices;
        static class Program
        {
            [DllImport("c", EntryPoint = "printf")] static extern int PrintOne(int format, int value);
            [DllImport("c", EntryPoint = "printf")] static extern int PrintTwo(int format, long value);
            [DllImport("c", EntryPoint = "puts")] static extern int Put(int text);
            [DllImport("c", EntryPoint = "puts")] static extern int PutAgain(int text);
            [DllImport("c", EntryPoint = "abs")] static extern int Abs(int value);
            static void Plain() { }
        }
        """;

    // Only an entry point with several declarations can be variadic, so only those are asked about.
    [Fact]
    public void AFunctionThePlannerFindsVariadicIsSoInEachOfItsDeclarations()
    {
        using var assembly = CompiledAssembly.Of(Source);
        var planner = new Planner(1);

        var read = Read(assembly, NativeLibraryBinding.All, planner);

        Assert.Equal(5, read.Imports.Count);
        Assert.Equal(new[] { Token(assembly, "PrintOne"), Token(assembly, "PrintTwo") }.Order(), read.VariadicCalls.Keys.Order());
        Assert.All(read.VariadicCalls.Values, call => Assert.Equal(new NativeVariadicCall(1), call));
        Assert.Equal([("printf", 2), ("puts", 1)], planner.Asked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AFunctionThatIsUnboundOrThatThePlannerRefusesIsNotVariadic(bool binds)
    {
        using var assembly = CompiledAssembly.Of(Source);

        var read = Read(assembly, new Binds(binds), new Planner(binds ? null : 1));

        Assert.Equal(5, read.Imports.Count);
        Assert.Empty(read.VariadicCalls);
    }

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        using var assembly = CompiledAssembly.Of(Source);
        var tables = assembly.Tables();
        var reader = Reader(NativeLibraryBinding.All, new Planner(1));

        Assert.Throws<ArgumentNullException>("reader", () => reader.Read(null!, DefinitionTokens.Image, tables.Signatures));
        Assert.Throws<ArgumentNullException>("signatures", () => reader.Read(tables.Reader, DefinitionTokens.Image, null!));
    }

    private static int Token(CompiledAssembly assembly, string name) => assembly.Key(assembly.Method(name)).MetadataToken;

    private static NativeVariadicDeclarationReader Reader(INativeImportBinder binder, INativeVariadicCallPlanner planner) =>
        new(NativeImportReaders.Create(), binder, planner, new NativeMarshallingStubPlanner());

    private static NativeImportDeclarations Read(CompiledAssembly assembly, INativeImportBinder binder, INativeVariadicCallPlanner planner)
    {
        var tables = assembly.Tables();
        return Reader(binder, planner).Read(tables.Reader, DefinitionTokens.Image, tables.Signatures);
    }

    private sealed class Binds(bool binds) : INativeImportBinder
    {
        bool INativeImportBinder.Binds(NativeImportDeclaration import) => binds;
    }

    private sealed class Planner(int? fixedParameters) : INativeVariadicCallPlanner
    {
        public List<(string EntryPoint, int Signatures)> Asked { get; } = [];

        public int? FixedParameters(string libraryName, string entryPoint, IReadOnlyCollection<MethodSignatureModel> declarations)
        {
            var signatures = declarations.Select(declaration => string.Join(",", declaration.ParameterSignatureTypes.Select(type => type.CanonicalName)))
                .Distinct().Count();
            Asked.Add((entryPoint, signatures));
            return signatures > 1 ? fixedParameters : null;
        }
    }
}
