// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;
using static ShownBodies;

public sealed class ExactArgumentBodyReaderTests
{
    private static readonly MethodInstanceModel Static = Method(1, "Sum", isStatic: true, Other, Other, Other);
    private static readonly MethodInstanceModel Instance = Method(2, "Next", isStatic: false, Other, Other);
    private readonly Parts _parts = new() { Body = Body(new CilBuilder().Return()) };
    private readonly Arranger _arranger = new();

    private ExactArgumentBodyReader Reader() => new(_parts, _parts, _arranger);

    // The rules see the parameter declared as the exact type, and the caller the method as it is.
    [Theory]
    [InlineData(true, 1, 1)]
    [InlineData(false, 1, 0)]
    public void AParameterIsDeclaredAsTheExactTypeAndNeverNull(bool isStatic, int argument, int parameter)
    {
        var method = isStatic ? Static : Instance;
        _parts.Body = _parts.Body! with { NonNullArguments = [0] };

        var read = Reader().Read(method, argument, Pair)!;

        var types = _parts.Given!.MethodInstance!.Signature.ParameterSignatureTypes;
        Assert.Equal(Pair, types[parameter]);
        Assert.Equal(types.Length - 1, types.Count(static type => type == Other));
        Assert.Equal([0, 1], _parts.Given.NonNullArguments.Order());
        Assert.Same(method, read.MethodInstance);
    }

    [Fact]
    public void AReceiverKeepsItsClassAndIsNeverNull()
    {
        Reader().Read(Instance, 0, Pair);

        Assert.Same(Instance, _parts.Given!.MethodInstance);
        Assert.Equal([0], _parts.Given.NonNullArguments);
    }

    [Fact]
    public void TheBodyIsArrangedAfterItIsSpecialized()
    {
        _parts.Specialized = Body(new CilBuilder().Op(CilOperation.Nop).Return());
        _arranger.Arranged = Body(new CilBuilder().Op(CilOperation.Nop).Op(CilOperation.Nop).Return());

        Assert.Equal("Nop Nop Return", Show(Reader().Read(Static, 0, Pair)!));
        Assert.Same(_parts.Specialized, _arranger.Given);
    }

    [Fact]
    public void AMethodWithoutABodyHasNone()
    {
        Assert.Null(Reader().Read(Static with { Definition = Static.Definition with { RelativeVirtualAddress = 0 } }, 0, Pair));
        _parts.Body = null;
        Assert.Null(Reader().Read(Static, 0, Pair));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ExactArgumentBodyReader(null!, _parts, _arranger));
        Assert.Throws<ArgumentNullException>(() => new ExactArgumentBodyReader(_parts, null!, _arranger));
        Assert.Throws<ArgumentNullException>(() => new ExactArgumentBodyReader(_parts, _parts, null!));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!, 0, Pair));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(Static, 0, null!));
    }

    // Leaves the body as it is unless another is given.
    private sealed class Arranger : IMethodSpecializer
    {
        public CilMethodBody? Arranged { get; set; }

        public CilMethodBody? Given { get; private set; }

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Given = body;
            return Arranged ?? body;
        }
    }

    private sealed class Parts : ICalleeMethodBodyReader, IMethodSpecializer
    {
        public CilMethodBody? Body { get; set; }

        public CilMethodBody? Specialized { get; set; }

        public CilMethodBody? Given { get; private set; }

        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
            throw new NotSupportedException();

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
            (body = Body) is not null;

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Given = body;
            return Specialized ?? body;
        }
    }
}
