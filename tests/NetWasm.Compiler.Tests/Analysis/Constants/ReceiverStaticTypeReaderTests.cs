// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;
using static SoleAllocatedTypeFixtures;

// The declared type of the value a GetType's receiver instruction pushes: an argument's, a local's, or none.
public sealed class ReceiverStaticTypeReaderTests
{
    private static readonly CliTypeIdentity First = Named("First");
    private static readonly CliTypeIdentity Second = Named("Second");

    private readonly Arguments _arguments = new(Second);

    [Fact]
    public void ConstructorRejectsMissingArguments() =>
        Assert.Throws<ArgumentNullException>(() => new ReceiverStaticTypeReader(null!));

    [Fact]
    public void AnArgumentHasTheTypeTheArgumentReaderDeclares()
    {
        var method = Method();

        var type = Reader().Read(method, Body(method, [First]), Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(2)));

        Assert.Equal(Second, type);
        Assert.Equal([(method, 2)], _arguments.Asked);
    }

    [Fact]
    public void AnArgumentTheReaderKnowsNothingOfHasNoType()
    {
        var arguments = new Arguments(null);

        var type = new ReceiverStaticTypeReader(arguments).Read(
            Method(), Body(Method(), []), Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)));

        Assert.Null(type);
    }

    [Fact]
    public void ALocalHasItsSignatureType()
    {
        var method = Method();

        var type = Reader().Read(method, Body(method, [First, Second]), Instruction(0, CilOperation.LoadLocal, new CilOperand.Index(0)));

        Assert.Equal(First, type);
        Assert.Empty(_arguments.Asked);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(-1)]
    public void ALocalOutsideTheLocalSignatureHasNoType(int local)
    {
        var method = Method();

        Assert.Null(Reader().Read(method, Body(method, [First, Second]), Instruction(0, CilOperation.LoadLocal, new CilOperand.Index(local))));
    }

    [Fact]
    public void AnythingElseHasNoType()
    {
        var method = Method();

        Assert.Null(Reader().Read(method, Body(method, [First]), Instruction(0, CilOperation.LoadNull)));
        Assert.Empty(_arguments.Asked);
    }

    private ReceiverStaticTypeReader Reader() => new(_arguments);

    private static CilMethodBody Body(MethodInstanceModel method, CliTypeIdentity[] locals) =>
        new(method.Definition, 4, [], [Instruction(0, CilOperation.Return)]) { LocalSignatureTypes = [.. locals] };

    private sealed class Arguments(CliTypeIdentity? answer) : IArgumentTypeReader
    {
        public List<(MethodInstanceModel Method, int Argument)> Asked { get; } = [];

        public CliTypeIdentity? Read(MethodInstanceModel method, int argument)
        {
            Asked.Add((method, argument));
            return answer;
        }
    }
}
