// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class VectorCallClassifierTests
{
    private static readonly AssemblyIdentity Program = new("program");
    private static readonly AssemblyIdentity Core = new(CoreLibrary.Name);
    private static readonly CliTypeIdentity I4 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Bool = CliTypeIdentity.Primitive("bool", CliValueKind.I4);

    [Theory]
    [InlineData("i1", true)]
    [InlineData("u1", true)]
    [InlineData("i2", true)]
    [InlineData("u2", true)]
    [InlineData("i4", true)]
    [InlineData("u4", true)]
    [InlineData("i8", true)]
    [InlineData("u8", true)]
    [InlineData("nativeint", true)]
    [InlineData("nativeuint", true)]
    [InlineData("f4", true)]
    [InlineData("f8", true)]
    [InlineData("char", false)]
    [InlineData("bool", false)]
    public void NumbersAreSupported(string element, bool supported)
    {
        var vector = Vector(CliTypeIdentity.Primitive(element, CliValueKind.I4));

        Assert.Equal(supported, Classify(vector, [vector]));
    }

    [Theory]
    [InlineData("Vector128`1", "System.Runtime.Intrinsics", true)]
    [InlineData("Vector64`1", "System.Runtime.Intrinsics", true)]
    [InlineData("Vector`1", "System.Numerics", true)]
    [InlineData("Nullable`1", "System", false)]
    public void AMethodWorksOnVectors(string name, string scope, bool works) =>
        Assert.Equal(works, Classify(I4, [Generic(Core, scope, name, I4)]));

    [Fact]
    public void EveryVectorHoldsASupportedType()
    {
        Assert.True(Classify(Vector(I4), [Vector(CliTypeIdentity.Primitive("u1", CliValueKind.I4)), I4]));
        Assert.False(Classify(Vector(I4), [Vector(Bool)]));
        Assert.False(Classify(Vector(Bool), [Vector(I4)]));
        Assert.False(Classify(Vector(CliTypeIdentity.GenericParameter(method: true, 0)), []));
        Assert.False(Classify(I4, [I4]));
        // A program's own type of the same name.
        Assert.False(Classify(I4, [Generic(Program, "System.Runtime.Intrinsics", "Vector128`1", I4)]));
    }

    // The called instance's types count, not the definition's, and with them the vector a method is called on.
    [Fact]
    public void AnInstanceNamesTheElementType()
    {
        var open = CliTypeIdentity.GenericParameter(method: false, 0);
        var method = Method(new(open, []));

        Assert.False(new VectorCallClassifier().WorksOnSupportedElements(method, null));
        Assert.True(new VectorCallClassifier().WorksOnSupportedElements(method, new(method, Vector(I4), [], new(I4, []))));
        Assert.False(new VectorCallClassifier().WorksOnSupportedElements(method, new(method, Vector(Bool), [], new(Bool, []))));
        Assert.True(new VectorCallClassifier().WorksOnSupportedElements(method, new(method, I4, [I4], new(Vector(I4), []))));
    }

    [Fact]
    public void TheMethodIsRequired() =>
        Assert.Throws<ArgumentNullException>(() => new VectorCallClassifier().WorksOnSupportedElements(null!, null));

    private static bool Classify(CliTypeIdentity result, CliTypeIdentity[] parameters) =>
        new VectorCallClassifier().WorksOnSupportedElements(Method(new(result, [.. parameters])), null);

    private static MethodDefinitionModel Method(MethodSignatureModel signature) =>
        new(new(Core, 0x06000001), new(Core, 0x02000001), "Call", true, signature, 1);

    private static CliTypeIdentity Vector(CliTypeIdentity element) => Generic(Core, "System.Runtime.Intrinsics", "Vector128`1", element);

    private static CliTypeIdentity Generic(AssemblyIdentity assembly, string scope, string name, CliTypeIdentity argument) =>
        CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(assembly, scope, name, isValueType: true), [argument]);
}
