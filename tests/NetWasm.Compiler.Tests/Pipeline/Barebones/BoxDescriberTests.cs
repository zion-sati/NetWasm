// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.GenericCycles;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class BoxDescriberTests
{
    private readonly BoxDescriber _describer = new(new TypeDisplayNamer());

    [Theory]
    [InlineData("Color", "boxing Color (to compare values of an enum, use ==)")]
    [InlineData("Plain", "boxing Plain (comparing or hashing it boxes too, unless it implements IEquatable<Plain> and GetHashCode, as a record struct does)")]
    public void ABoxOfTheProgramsOwnTypeSaysHowToDoWithoutIt(string type, string description) =>
        Assert.Equal(description, _describer.Describe(CliTypeIdentity.Named(EmissionFixtures.App, "", type, true), BarebonesFixtures.Program()));

    [Fact]
    public void ABoxOfALibraryTypeIsOnlyNamed() =>
        Assert.Equal("boxing int", _describer.Describe(CliTypeIdentity.Primitive("i4", CliValueKind.I4), BarebonesFixtures.Program()));

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>("names", () => new BoxDescriber(null!));
        Assert.Throws<ArgumentNullException>("type", () => _describer.Describe(null!, BarebonesFixtures.Program()));
        Assert.Throws<ArgumentNullException>("program", () => _describer.Describe(BarebonesFixtures.Class("Plain"), null!));
    }
}
