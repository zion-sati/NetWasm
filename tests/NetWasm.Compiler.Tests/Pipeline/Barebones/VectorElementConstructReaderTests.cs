// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.GenericCycles;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class VectorElementConstructReaderTests
{
    private const string Message = ": a vector's elements are integers of 1 to 8 bytes, float or double, so read a char as a ushort";

    // What the fake resolves an instruction's call to.
    private MethodInstanceModel? _called;

    [Theory]
    [InlineData("char", true)]
    [InlineData("bool", true)]
    [InlineData("u2", false)]
    [InlineData("f8", false)]
    public void AVectorOfATypeWithoutLanesIsRefused(string element, bool refused)
    {
        var vector = Vector(element);
        BarebonesConstruct[] expected = refused ? [new(0x20, new TypeDisplayNamer().Name(vector) + Message)] : [];

        _called = Method("Sum", CliTypeIdentity.Primitive("i4", CliValueKind.I4), vector);
        Assert.Equal(expected, Read());
        _called = Method("Create", vector);
        Assert.Equal(expected, Read());
        _called = BarebonesFixtures.Method(1, "get_Count", vector);
        Assert.Equal(expected, Read());
    }

    [Fact]
    public void OneVectorOfTheCallIsEnough()
    {
        _called = Method("As", Vector("char"), Vector("i4"));

        Assert.Equal([new(0x20, new TypeDisplayNamer().Name(Vector("char")) + Message)], Read());
    }

    [Fact]
    public void OtherCallsAndInstructionsAreAllowed()
    {
        Assert.Empty(Read());
        _called = Method("Sum", CliTypeIdentity.Primitive("i4", CliValueKind.I4));
        Assert.Empty(Read());
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>("calledMethods", () => new VectorElementConstructReader(null!, new TypeDisplayNamer()));
        Assert.Throws<ArgumentNullException>("names", () => new VectorElementConstructReader(Calls(), null!));
        var reader = new VectorElementConstructReader(Calls(), new TypeDisplayNamer());
        Assert.Throws<ArgumentNullException>("body", () => reader.Read(null!, BarebonesFixtures.Program(), EmissionFixtures.Options).ToArray());
        Assert.Throws<ArgumentNullException>("program", () => reader.Read(Body, null!, EmissionFixtures.Options).ToArray());
    }

    private static CliTypeIdentity Vector(string element) => CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(new(CoreLibrary.Name), "System.Runtime.Intrinsics", "Vector128`1", isValueType: true),
        [CliTypeIdentity.Primitive(element, CliValueKind.I4)]);

    private static MethodInstanceModel Method(string name, CliTypeIdentity result, params CliTypeIdentity[] parameters) =>
        BarebonesFixtures.Method(1, name) with { Signature = new(result, [.. parameters]) };

    private BarebonesConstruct[] Read() => [.. new VectorElementConstructReader(Calls(), new TypeDisplayNamer())
        .Read(Body, BarebonesFixtures.Program(), EmissionFixtures.Options)];

    private ICalledMethodResolverFactory Calls() => EmissionFixtures.Fake<ICalledMethodResolverFactory>((_, _) =>
        EmissionFixtures.Fake<ICalledMethodResolver>((_, _) => _called));

    private static CilMethodBody Body { get; } = new(ValidationTestData.Method(), 1, [],
        [new(0, 1, CilOperation.Call, new CilOperand.None()) { OriginalOffset = 0x20 }]);
}
