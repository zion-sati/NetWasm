// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AllocatedTypeItemReaderTests
{
    private static readonly MethodInstanceModel Caller = Method(0x06000001);
    private static readonly CliTypeIdentity Made = CliTypeIdentity.SzArray(CliTypeIdentity.Primitive("i4", CliValueKind.I4));
    private static readonly CliTypeIdentity New = CliTypeIdentity.SzArray(CliTypeIdentity.Primitive("i8", CliValueKind.I8));

    // However the program made its objects so far, a method may be the first to name the type.
    [Fact]
    public void ATypeTheProgramMakesObjectsOfIsHeldHoweverItIsNamed()
    {
        var hasher = new ProgramItemHasher();

        Assert.Equal(
            [hasher.Hash(ProgramItemKinds.RuntimeTypes, Made.CanonicalName), hasher.Hash(ProgramItemKinds.TypeObjects, Made.CanonicalName),
                hasher.Hash(ProgramItemKinds.ConstructedTypes, Made.CanonicalName), hasher.Hash(ProgramItemKinds.AllocatedTypes, Made.CanonicalName)],
            new AllocatedTypeItemReader(hasher).Read(Names([Made, New], [New, Made]), NoSites, Program() with { AllocatedTypes = [Made] },
                EditedMethodFixtures.Metadata()));
    }

    [Fact]
    public void AMethodThatNamesNoTypeHoldsNothing() => Assert.Empty(new AllocatedTypeItemReader(new ProgramItemHasher()).Read(
        Names([], []), NoSites, Program() with { AllocatedTypes = [Made] }, EditedMethodFixtures.Metadata()));

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new AllocatedTypeItemReader(new ProgramItemHasher());

        Assert.Throws<ArgumentNullException>("analysis", () => reader.Read(null!, NoSites, Program(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("sites", () => reader.Read(EditedMethodFixtures.Analysis(Caller), null!, Program(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("program", () => reader.Read(EditedMethodFixtures.Analysis(Caller), NoSites, null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(EditedMethodFixtures.Analysis(Caller), NoSites, Program(), null!));
        Assert.Throws<ArgumentNullException>("hasher", () => new AllocatedTypeItemReader(null!));
    }

    private static ReachableMethodAnalysis Names(CliTypeIdentity[] runtime, CliTypeIdentity[] constructed)
    {
        var analysis = EditedMethodFixtures.Analysis(Caller);
        return analysis with { Instructions = analysis.Instructions with { RuntimeTypes = [.. runtime], TypeObjects = [.. runtime], ConstructedTypes = [.. constructed], AllocatedTypes = [.. constructed] } };
    }
}
