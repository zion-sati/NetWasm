// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Wasm.Tests;

// The emitters' CoreLib types (System.Object, System.Exception, System.EnumAlgorithms) among the program's type
// descriptors: CoreLib's definition even when the program declares a type of the same name.
public sealed class ProgramCoreLibraryTypeFinderTests
{
    private static readonly AssemblyIdentity CoreLib = new(CoreLibrary.Name);
    private static readonly AssemblyIdentity Program = new("Probe");

    [Fact]
    public void ConstructorRejectsMissingDependencies()
    {
        var types = new Types([]);
        var namesakes = new TypeNamesakeResolver();
        Assert.Throws<ArgumentNullException>("descriptors", () => new ProgramCoreLibraryTypeFinder(null!, types, namesakes));
        Assert.Throws<ArgumentNullException>("types", () => new ProgramCoreLibraryTypeFinder(types, null!, namesakes));
        Assert.Throws<ArgumentNullException>("namesakes", () => new ProgramCoreLibraryTypeFinder(types, types, null!));
    }

    [Fact]
    public void FindRejectsAnEmptyName()
    {
        var finder = Finder();
        Assert.Throws<ArgumentNullException>(() => ((IProgramCoreLibraryTypeFinder)finder).Find(null!));
        Assert.Throws<ArgumentException>(() => ((IProgramCoreLibraryTypeFinder)finder).Find(" "));
    }

    [Fact]
    public void FindTakesTheProgramsOnlyTypeOfTheName()
    {
        var exception = Type(CoreLib, 1, "System", "Exception");
        var finder = Finder(Type(CoreLib, 2, "System", "Object"), exception);

        Assert.Same(exception, ((IProgramCoreLibraryTypeFinder)finder).Find("System.Exception"));
    }

    [Fact]
    public void FindHasNoAnswerWhenTheProgramHasNoTypeOfTheName()
    {
        var finder = Finder(Type(CoreLib, 2, "System", "Object"));
        Assert.Null(((IProgramCoreLibraryTypeFinder)finder).Find("System.Exception"));
    }

    // A program's own System.EnumAlgorithms beside CoreLib's, in either order: CoreLib's is the one the emitters mean.
    [Fact]
    public void FindTakesCoreLibsAmongNamesakes()
    {
        var own = Type(Program, 1, "System", "EnumAlgorithms");
        var coreLib = Type(CoreLib, 1, "System", "EnumAlgorithms");

        Assert.Same(coreLib, ((IProgramCoreLibraryTypeFinder)Finder(own, coreLib)).Find("System.EnumAlgorithms"));
        Assert.Same(coreLib, ((IProgramCoreLibraryTypeFinder)Finder(coreLib, own)).Find("System.EnumAlgorithms"));
    }

    // The emitters' System.Object: compiler rules match that name bare, so a program's own one fails the lookup even
    // beside CoreLib's.
    [Fact]
    public void FindFailsOnNamesakesOfANameRulesMatchBare()
    {
        var finder = Finder(Type(Program, 1, "System", "Object"), Type(CoreLib, 1, "System", "Object"));

        var failure = Assert.Throws<CompilerException>(() => ((IProgramCoreLibraryTypeFinder)finder).Find("System.Object"));
        Assert.Equal(DiagnosticCode.AssemblyResolution, failure.Diagnostic.Code);
        Assert.Contains($"defined in Probe, {CoreLibrary.Name}", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void FindNamesTheAssembliesOfNamesakesNoneOfWhichIsCoreLibs()
    {
        var finder = Finder(
            Type(Program, 1, "System", "EnumAlgorithms"),
            Type(new AssemblyIdentity("Library"), 1, "System", "EnumAlgorithms"));

        var failure = Assert.Throws<CompilerException>(() => ((IProgramCoreLibraryTypeFinder)finder).Find("System.EnumAlgorithms"));
        Assert.Equal(DiagnosticCode.AssemblyResolution, failure.Diagnostic.Code);
        Assert.Contains("defined in Probe, Library", failure.Message, StringComparison.Ordinal);
    }

    private static TypeDefinitionModel Type(AssemblyIdentity assembly, int row, string space, string name) =>
        new(new EntityKey(assembly, 0x02000000 | row), space, name, false, [], []);

    private static ProgramCoreLibraryTypeFinder Finder(params TypeDefinitionModel[] types)
    {
        var program = new Types([.. types]);
        return new ProgramCoreLibraryTypeFinder(program, program, new TypeNamesakeResolver());
    }

    // The program's type descriptors, one a definition, in the given order, and the definitions they name.
    private sealed class Types(ImmutableArray<TypeDefinitionModel> types) : ITypeDescriptorSource, ITypeRepository
    {
        public ImmutableArray<TypeDescriptorLayout> TypeDescriptors =>
            [.. types.Select((type, index) => new TypeDescriptorLayout(type.Key, index + 1, 0, 16, [], null))];

        public ImmutableArray<ConstructedTypeDescriptorLayout> ConstructedTypeDescriptors => [];

        public ImmutableArray<ValueTypeDescriptorLayout> ValueTypeDescriptors => [];

        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => types.First(type => type.Key == key);
    }
}
