// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Arrays.ElementRangeFixture;

namespace NetWasm.Compiler.Tests.Analysis;

// The reader over in-memory bodies: which type a local or argument is declared with. The fixture's body declares
// locals int, int[], int, object, long; its method is static Run(int[], int). A body's method instance answers for its
// arguments through the argument reader, a fake here.
public sealed class SlotDeclaredTypeReaderTests
{
    private static readonly CliTypeIdentity Answer = CliTypeIdentity.Named(Assembly, "Test", "Answer", false);

    [Fact]
    public void ReadsALocalsDeclaredType()
    {
        Assert.Equal(Ints, Reader().Read(Body([]), (false, 1)));
        Assert.Equal(LongType, Reader().Read(Body([]), (false, 4)));
    }

    [Fact]
    public void ALocalPastTheDeclarationsHasNoType()
    {
        Assert.Null(Reader().Read(Body([]) with { LocalSignatureTypes = [IntType] }, (false, 1)));
        Assert.Null(Reader().Read(Body([]), (false, -1)));
    }

    // A body that names its method instance takes every argument's type from the instance, receiver included.
    [Fact]
    public void AnArgumentOfABodyWithAnInstanceIsTheInstancesArgument()
    {
        var arguments = new Arguments();
        var body = Body([]);

        Assert.Equal(Answer, Reader(arguments).Read(body, (true, 1)));
        Assert.Equal([(body.MethodInstance!, 1)], arguments.Calls);
    }

    // Without an instance the definition's signature declares the parameters; a receiver has no type.
    [Fact]
    public void ABodyWithoutAnInstanceReadsTheDefinitionsParameters()
    {
        var arguments = new Arguments();
        var body = Body([]) with { MethodInstance = null };
        Assert.Equal(Ints, Reader(arguments).Read(body, (true, 0)));
        Assert.Equal(IntType, Reader(arguments).Read(body, (true, 1)));
        Assert.Null(Reader(arguments).Read(body, (true, 2)));
        Assert.Null(Reader(arguments).Read(body, (true, -1)));

        var owner = ArgumentTypeReaderTests.Owner(isValueType: false);
        var instance = Body([], ArgumentTypeReaderTests.Instance(owner, LongType)) with { MethodInstance = null };
        Assert.Null(Reader(arguments).Read(instance, (true, 0)));
        Assert.Equal(LongType, Reader(arguments).Read(instance, (true, 1)));
        Assert.Empty(arguments.Calls);
    }

    [Fact]
    public void RejectsAMissingBody() => Assert.Throws<ArgumentNullException>(() => Reader().Read(null!, (false, 0)));

    [Fact]
    public void RejectsAMissingArgumentReader() => Assert.Throws<ArgumentNullException>(() => new SlotDeclaredTypeReader(null!));

    private static SlotDeclaredTypeReader Reader(Arguments? arguments = null) => new(arguments ?? new Arguments());

    private sealed class Arguments : IArgumentTypeReader
    {
        public List<(MethodInstanceModel Method, int Argument)> Calls { get; } = [];

        public CliTypeIdentity? Read(MethodInstanceModel method, int argument)
        {
            Calls.Add((method, argument));
            return Answer;
        }
    }
}
