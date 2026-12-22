// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

public sealed class ReadOnlySpanDataResolverTests
{
    // The resolver composed of the real target reader: the exact runtime helper and an RVA field give immutable
    // provenance, and any contract mismatch falls back.
    [Fact]
    public void ExactRuntimeHelperAndRvaFieldProduceImmutableProvenance()
    {
        var fixture = new CreateSpanFixture();

        var resolved = Create().Resolve(fixture.Target, fixture.Field);

        Assert.NotNull(resolved);
        Assert.Equal(fixture.Field, resolved.Field);
        Assert.Equal(fixture.Span, resolved.SpanType);
        Assert.Equal(fixture.Element, resolved.ElementType);
        Assert.Equal(2, resolved.ElementCount);
    }

    [Theory]
    [InlineData("bool", CliValueKind.I4, 1)]
    [InlineData("char", CliValueKind.I4, 2)]
    [InlineData("f4", CliValueKind.F4, 4)]
    [InlineData("u8", CliValueKind.I8, 8)]
    public void EverySupportedPrimitiveWidthProducesTwoElements(
        string canonicalName,
        CliValueKind stackKind,
        int elementSize)
    {
        var fixture = new CreateSpanFixture(
            elementCanonicalName: canonicalName,
            elementStackKind: stackKind,
            elementSize: elementSize);

        var resolved = Create().Resolve(fixture.Target, fixture.Field);

        Assert.NotNull(resolved);
        Assert.Equal($"primitive:{canonicalName}", resolved.ElementType.CanonicalName);
        Assert.Equal(2, resolved.ElementCount);
        Assert.Equal(elementSize * 2, resolved.Field.Definition.InitialData.Length);
    }

    [Fact]
    public void AnEnumElementCountsByItsUnderlyingPrimitivesWidth()
    {
        var element = CliTypeIdentity.Named(new AssemblyIdentity("App"), "App", "Color", isValueType: true, CliValueKind.I4)
            .WithStackStorageType(CliTypeIdentity.Primitive("i2", CliValueKind.I4));
        var fixture = new CreateSpanFixture(elementSize: 2, element: element);

        var resolved = Create().Resolve(fixture.Target, fixture.Field);

        Assert.NotNull(resolved);
        Assert.Equal(element, resolved.ElementType);
        Assert.Equal(2, resolved.ElementCount);
    }

    [Fact]
    public void AStructElementWithoutAPrimitiveStorageIsNotConstantData()
    {
        var element = CliTypeIdentity.Named(new AssemblyIdentity("App"), "App", "Pair", isValueType: true);
        var fixture = new CreateSpanFixture(element: element);

        Assert.Null(Create().Resolve(fixture.Target, fixture.Field));
    }

    [Theory]
    [InlineData(CreateSpanFault.UnsupportedElement)]
    [InlineData(CreateSpanFault.InstanceField)]
    [InlineData(CreateSpanFault.DefaultData)]
    [InlineData(CreateSpanFault.EmptyData)]
    [InlineData(CreateSpanFault.PartialElement)]
    public void AnyDataMismatchFallsBack(CreateSpanFault fault)
    {
        var fixture = new CreateSpanFixture(fault);

        Assert.Null(Create().Resolve(fixture.Target, fixture.Field));
    }

    [Fact]
    public void ANonCreateSpanTargetIsNeverResolvedAndItsFieldIsNeverRead()
    {
        var fixture = new CreateSpanFixture();
        var targets = new Targets(null);

        Assert.Null(new ReadOnlySpanDataResolver(targets, CreateSpanFixture.Definitions).Resolve(fixture.Target, fixture.Field));
        Assert.Same(fixture.Target, targets.Asked);
    }

    [Fact]
    public void TheSpanAndElementTypesComeFromTheTargetReader()
    {
        var fixture = new CreateSpanFixture();
        var other = new CreateSpanFixture(elementCanonicalName: "u2", elementStackKind: CliValueKind.I4, elementSize: 2);
        var targets = new Targets(new CreateSpanTarget(other.Span, other.Element));

        var resolved = new ReadOnlySpanDataResolver(targets, CreateSpanFixture.Definitions)
            .Resolve(fixture.Target, fixture.Field);

        Assert.NotNull(resolved);
        Assert.Equal(other.Span, resolved.SpanType);
        Assert.Equal(other.Element, resolved.ElementType);
        Assert.Equal(1, resolved.ElementCount);
    }

    [Fact]
    public void RejectsMissingDependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new ReadOnlySpanDataResolver(null!, CreateSpanFixture.Definitions));
        Assert.Throws<ArgumentNullException>(() => new ReadOnlySpanDataResolver(new Targets(null), null!));
    }

    private static IReadOnlySpanDataResolver Create() => Assert.IsAssignableFrom<IReadOnlySpanDataResolver>(
        new ReadOnlySpanDataResolver(new CreateSpanTargetReader(), CreateSpanFixture.Definitions));

    private sealed class Targets(CreateSpanTarget? answer) : ICreateSpanTargetReader
    {
        public MethodInstanceModel? Asked { get; private set; }

        public CreateSpanTarget? Read(MethodInstanceModel? target)
        {
            Asked = target;
            return answer;
        }
    }
}
