// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Analysis.Reachability;

public sealed class AllocationMethodFinderTests
{
    private static readonly CliTypeIdentity Node = CliTypeIdentity.Named(EmissionFixtures.App, "", "Node", false);

    [Fact]
    public void ALibraryAllocatesObjectsAndArraysWithMethodsOfItsOwn()
    {
        var finder = new LibraryAllocationMethodFinder(Types(), Methods);

        Assert.Equal("AllocateObject", finder.Find(Node)!.Definition.Name);
        Assert.Equal("AllocateArray", finder.Find(CliTypeIdentity.SzArray(Node))!.Definition.Name);
    }

    [Fact]
    public void LiteralsAndValuesAreNotAllocated()
    {
        var finder = new LibraryAllocationMethodFinder(Types(), Methods);

        Assert.Null(finder.Find(CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false)));
        Assert.Null(finder.Find(CliTypeIdentity.Named(EmissionFixtures.App, "", "Point", true)));
    }

    [Fact]
    public void AMissingMethodIsNamed()
    {
        var finder = new LibraryAllocationMethodFinder(Types(methods: 1), Methods);

        var failure = Assert.Throws<CompilerException>(() => finder.Find(CliTypeIdentity.SzArray(Node)));

        Assert.Contains("AllocateArray", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ARuntimeAllocatesWithNoMethodAndABarebonesObjectHasNoFinalizer()
    {
        Assert.Null(new RuntimeAllocationMethodFinder().Find(Node));
        Assert.Null(new NoFinalizers().Resolve(Node));
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>("types", () => new LibraryAllocationMethodFinder(null!, Methods));
        Assert.Throws<ArgumentNullException>("methods", () => new LibraryAllocationMethodFinder(Types(), null!));
        Assert.Throws<ArgumentNullException>("type", () => new LibraryAllocationMethodFinder(Types(), Methods).Find(null!));
    }

    // What a failed check does and what a new calls differ by program, so a session is told both.
    [Fact]
    public void ASessionNeedsTheProgramsChecksAndAllocations()
    {
        Assert.Throws<ArgumentNullException>("failedChecks", () => Session(null!, new RuntimeAllocationMethodFinder()));
        Assert.Throws<ArgumentNullException>("allocationMethods", () => Session(new TrappingFailedChecks(), null!));
    }

    private static ReachabilitySessionFactory Session(IFailedCheckClassifier checks, IAllocationMethodFinder allocations) => new(
        null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!,
        checks, allocations);

    private static ITypeFinder Types(int methods = 2) => EmissionFixtures.Fake<ITypeFinder>((_, arguments) => ValidationTestData.Type() with
    {
        Name = (string)arguments[0]!,
        Methods = [.. Enumerable.Range(1, methods).Select(static token => new EntityKey(EmissionFixtures.App, token))],
    });

    private static IMethodRepository Methods => EmissionFixtures.Fake<IMethodRepository>((_, arguments) => ValidationTestData.Method() with
    {
        Key = (EntityKey)arguments[0]!,
        Name = ((EntityKey)arguments[0]!).MetadataToken == 1 ? "AllocateObject" : "AllocateArray",
    });
}
