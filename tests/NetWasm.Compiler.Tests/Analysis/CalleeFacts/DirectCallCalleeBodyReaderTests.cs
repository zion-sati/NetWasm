// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.CalleeFacts;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Analysis.ReturnedArguments;

namespace NetWasm.Compiler.Tests.Analysis.CalleeFacts;

public sealed class DirectCallCalleeBodyReaderTests
{
    private static readonly CilMethodBody Plain = ReturnedArgumentsKit.Body([], [], new CilBuilder().Return());
    private static readonly CilMethodBody Constrained = ReturnedArgumentsKit.Body([], [], new CilBuilder().Op(CilOperation.Constrained).Return());

    [Fact]
    public void OnlyABodyThatCallsOnATypeParameterIsSpecialized()
    {
        Assert.True(Reader(Plain).TryReadMethodBody(Plain.MethodInstance!, out var plain));
        Assert.True(Reader(Constrained).TryReadMethodBody(Constrained.MethodInstance!, out var specialized));

        Assert.Same(Plain, plain);
        Assert.Equal(CilOperation.Nop, Assert.Single(specialized.Instructions).Operation);
    }

    [Fact]
    public void ADefinitionsBodyIsTheInnerReaders()
    {
        Assert.True(Reader(Constrained).TryReadMethodBody(Constrained.MethodInstance!.Definition, out var body));
        Assert.Same(Constrained, body);
    }

    [Fact]
    public void ABodyThatCannotBeReadStaysUnread()
    {
        Assert.False(Reader(null).TryReadMethodBody(Plain.MethodInstance!, out var body));
        Assert.Null(body);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new DirectCallCalleeBodyReader(null!, new Specializer()));
        Assert.Throws<ArgumentNullException>(() => new DirectCallCalleeBodyReader(new Bodies(null), null!));
    }

    private static DirectCallCalleeBodyReader Reader(CilMethodBody? body) => new(new Bodies(body), new Specializer());

    private sealed class Bodies(CilMethodBody? read) : ICalleeMethodBodyReader
    {
        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body) => (body = read) is not null;

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body) => (body = read) is not null;
    }

    private sealed class Specializer : IMethodSpecializer
    {
        public CilMethodBody Rewrite(CilMethodBody body) => body with { Instructions = [new(0, 1, CilOperation.Nop, new CilOperand.None())] };
    }
}
