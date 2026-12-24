// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using System.Collections.Immutable;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Tests;

public sealed class MetadataTypeFinderTests
{
    [Fact]
    public void NameLookupUsesCanonicalDefinitionsWithoutHidingUnrelatedAmbiguity()
    {
        var original = MetadataActorTestData.Type;
        var platform = new AssemblyIdentity("Platform");
        var target = original with { Key = original.Key with { Assembly = platform } };
        var packageOnly = original with { Name = "PackageOnly", Key = original.Key with { MetadataToken = 2 } };
        var source = new MetadataAssemblySnapshot(original.Key.Assembly, null!,
            new Dictionary<int, TypeDefinitionModel>(), new Dictionary<int, FieldDefinitionModel>(),
            new Dictionary<int, MethodDefinitionModel>(), new Dictionary<int, EntityHandle>())
        {
            AssemblyIdentityAliases = new AssemblyIdentityAliases(ImmutableDictionary<string, string>.Empty,
                ImmutableDictionary<(AssemblyIdentity, string), AssemblyIdentity>.Empty
                    .Add((original.Key.Assembly, original.FullName), platform))
        };
        var assemblies = new Dictionary<string, MetadataAssemblySnapshot> { [original.Key.Assembly.Name] = source };
        var finder = new MetadataTypeFinder([original, target, packageOnly],
            MetadataActorTestData.CreateAvailabilityValidator(), new TypeNamesakeResolver(), assemblies);

        Assert.Same(target, finder.FindType(original.FullName, "a test"));
        Assert.Same(packageOnly, finder.FindType(packageOnly.FullName, "a test"));
        var missing = new MetadataTypeFinder([original, packageOnly],
            MetadataActorTestData.CreateAvailabilityValidator(), new TypeNamesakeResolver(), assemblies);
        Assert.Throws<CompilerException>(() => missing.FindType(original.FullName, "a test"));
        var unrelated = original with { Key = original.Key with { Assembly = new("Unrelated") } };
        var ambiguous = new MetadataTypeFinder([original, target, unrelated],
            MetadataActorTestData.CreateAvailabilityValidator(), new TypeNamesakeResolver(), assemblies);
        // An ambiguous name says which assemblies define it; a missing one has none to name.
        var duplicate = Assert.Throws<CompilerException>(() => ambiguous.FindType(original.FullName, "a test"));
        Assert.Contains("defined in Platform, Unrelated", duplicate.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("defined in", Assert.Throws<CompilerException>(() =>
            missing.FindType(original.FullName, "a test")).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void FindTypeRequiresOneNamedMatch()
    {
        var finder = new MetadataTypeFinder(
            [MetadataActorTestData.Type],
            MetadataActorTestData.CreateAvailabilityValidator(), new TypeNamesakeResolver());

        Assert.Same(
            MetadataActorTestData.Type,
            ((ITypeFinder)finder).FindType("Test.Namespace.Sample", "a test"));
        Assert.Throws<ArgumentException>(() => ((ITypeFinder)finder).FindType("", "a test"));
        Assert.Throws<CompilerException>(() =>
            ((ITypeFinder)finder).FindType("Missing", "a test"));

        finder = new MetadataTypeFinder(
            [MetadataActorTestData.Type, MetadataActorTestData.Type],
            MetadataActorTestData.CreateAvailabilityValidator(), new TypeNamesakeResolver());
        Assert.Throws<CompilerException>(() =>
            ((ITypeFinder)finder).FindType("Test.Namespace.Sample", "a test"));
    }

    // A program or library may declare its own type of a CoreLib name (a RuntimeHelpers.GetSubArray polyfill); the
    // compiler's lookups name CoreLib's types, so the namesake resolver is asked with CoreLib as the owner, and its
    // answer is the lookup's.
    [Fact]
    public void FindTypeAsksTheNamesakeResolverWithCoreLibAsTheOwner()
    {
        var own = MetadataActorTestData.Type;
        var coreLib = own with { Key = own.Key with { Assembly = new AssemblyIdentity(CoreLibrary.Name) } };
        var namesakes = new LastNamesake();
        var finder = new MetadataTypeFinder([own, coreLib], MetadataActorTestData.CreateAvailabilityValidator(), namesakes);

        Assert.Same(coreLib, ((ITypeFinder)finder).FindType(own.FullName, "a test"));
        Assert.Equal(CoreLibrary.Name, namesakes.Owner);
        Assert.Equal([own, coreLib], namesakes.Named);
        Assert.Throws<ArgumentNullException>("namesakes", () =>
            new MetadataTypeFinder([own], MetadataActorTestData.CreateAvailabilityValidator(), null!));
    }

    // With the real resolver: a program's RuntimeHelpers polyfill beside CoreLib's is CoreLib's, in either order; a
    // program's own System.String fails, as compiler rules match that name bare.
    [Fact]
    public void FindTypeTakesCoreLibsAmongNamesakesOnlyWhereTheNameAllowsIt()
    {
        var own = MetadataActorTestData.Type with { Namespace = "System.Runtime.CompilerServices", Name = "RuntimeHelpers" };
        var coreLib = own with { Key = own.Key with { Assembly = new AssemblyIdentity(CoreLibrary.Name) } };
        foreach (var types in new[] { new[] { own, coreLib }, [coreLib, own] })
        {
            var finder = new MetadataTypeFinder([.. types], MetadataActorTestData.CreateAvailabilityValidator(), new TypeNamesakeResolver());
            Assert.Same(coreLib, ((ITypeFinder)finder).FindType(own.FullName, "a test"));
        }

        var text = own with { Namespace = "System", Name = "String" };
        var strings = new MetadataTypeFinder([text, text with { Key = coreLib.Key }],
            MetadataActorTestData.CreateAvailabilityValidator(), new TypeNamesakeResolver());
        var failure = Assert.Throws<CompilerException>(() => ((ITypeFinder)strings).FindType("System.String", "a test"));
        Assert.Equal(DiagnosticCode.AssemblyResolution, failure.Diagnostic.Code);
        Assert.Contains($"defined in {own.Key.Assembly.Name}, {CoreLibrary.Name}", failure.Message, StringComparison.Ordinal);
    }

    // A type that no assembly declares is named with the feature that needs it.
    [Fact]
    public void AMissingTypeIsNamedWithTheFeatureThatNeedsIt()
    {
        var finder = new MetadataTypeFinder([MetadataActorTestData.Type],
            MetadataActorTestData.CreateAvailabilityValidator(), new TypeNamesakeResolver());

        var failure = Assert.Throws<CompilerException>(() => finder.FindType("System.Delegate", "a delegate"));

        Assert.Equal(DiagnosticCode.AssemblyResolution, failure.Diagnostic.Code);
        Assert.Equal("type 'System.Delegate' was not found: it is needed for a delegate", failure.Diagnostic.Message);
        Assert.Throws<ArgumentException>("feature", () => finder.FindType("Test.Namespace.Sample", " "));
        Assert.Throws<ArgumentNullException>("feature", () => finder.FindType("Test.Namespace.Sample", null!));
    }

    [Fact]
    public void FindTypeReusesItsImmutableIndexWithoutPerLookupAllocation()
    {
        var finder = new MetadataTypeFinder(
            [MetadataActorTestData.Type],
            MetadataActorTestData.CreateAvailabilityValidator(), new TypeNamesakeResolver());

        _ = ((ITypeFinder)finder).FindType("Test.Namespace.Sample", "a test");
        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        for (var index = 0; index < 256; index++)
        {
            Assert.Same(
                MetadataActorTestData.Type,
                ((ITypeFinder)finder).FindType("Test.Namespace.Sample", "a test"));
        }
        var allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

        Assert.Equal(0, allocatedBytes);
    }

    // Answers with the last namesake, recording what it was asked.
    private sealed class LastNamesake : ITypeNamesakeResolver
    {
        public string? Owner { get; private set; }
        public TypeDefinitionModel[] Named { get; private set; } = [];

        public TypeDefinitionModel? Resolve(ReadOnlySpan<TypeDefinitionModel> named, string owner)
        {
            Owner = owner;
            Named = named.ToArray();
            return named.Length == 0 ? null : named[^1];
        }
    }
}
