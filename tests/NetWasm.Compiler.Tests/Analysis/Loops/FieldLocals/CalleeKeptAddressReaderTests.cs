// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;

using static FieldLocalsKit;

public sealed class CalleeKeptAddressReaderTests
{
    private static readonly MethodInstanceModel First = Method(2, addresses: 2);
    private static readonly MethodInstanceModel Second = Method(3);
    private static readonly MethodInstanceModel Third = Method(4);

    public static TheoryData<string> Shapes() => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Shapes))]
    public void AMethodKeepsAnAddressThatItOrItsCalleesStoreAway(string shape)
    {
        var (bodies, expected) = Cases[shape];

        Assert.Equal(expected, Keepers(new Bodies(bodies)).Keeps(First, 0));
    }

    // Each of three methods calls the next and the last calls the first.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MethodsThatCallOneAnotherAnswerTheSameInAnyOrder(bool keeps)
    {
        MethodInstanceModel[] methods = [First, Second, Third];
        var bodies = new Bodies(
            BodyOf(First, static code => code.Argument(0).Call(Second).Return()),
            BodyOf(Second, static code => code.Argument(0).Call(Third).Return()),
            BodyOf(Third, code => (keeps ? code.Argument(0).Set(1) : code).Argument(0).Argument(0).Call(First).Return()));

        Assert.All(Enumerable.Range(0, 3), start =>
        {
            var reader = Keepers(bodies);
            Assert.All(Enumerable.Range(0, 3), step => Assert.Equal(keeps, reader.Keeps(methods[(start + step) % 3], 0)));
        });
    }

    [Fact]
    public void AnAnswerIsFoundOnce()
    {
        var bodies = new Bodies(BodyOf(First, static code => code.Argument(0).Call(Second).Return()),
            BodyOf(Second, static code => code.Argument(0).Set(1).Return()),
            BodyOf(Third, static code => code.Argument(0).Call(Harmless).Return()), BodyOf(Harmless, static code => code.Return()));
        var reader = Keepers(bodies);

        Assert.True(reader.Keeps(Second, 0));
        Assert.True(reader.Keeps(First, 0));
        Assert.True(reader.Keeps(First, 0));
        Assert.False(reader.Keeps(Harmless, 0));
        Assert.False(reader.Keeps(Third, 0));
        Assert.Equal(4, bodies.Reads);
    }

    [Fact]
    public void AMethodTheCompilerAnswersForKeepsTheAddress() =>
        Assert.True(Keepers(new Bodies(BodyOf(First, static code => code.Return())), First).Keeps(First, 0));

    [Fact]
    public void AMethodWithoutABodyKeepsTheAddress()
    {
        var external = Method(5, external: true);

        Assert.True(Keepers(new Bodies(BodyOf(external, static code => code.Return()))).Keeps(external, 0));
    }

    // A pointer, or an argument the signature does not have.
    [Fact]
    public void AnArgumentThatIsNoTypedAddressIsKept()
    {
        var method = Method(6);
        var pointer = method with
        {
            Signature = MethodSignatureModel.Create(
                method.Signature.ReturnSignatureType, CliTypeIdentity.FromStackKind(CliValueKind.NativeInt)),
        };
        var reader = Keepers(new Bodies(BodyOf(method, static code => code.Return())));

        Assert.True(reader.Keeps(method, 1));
        Assert.True(Keepers(new Bodies(BodyOf(method, static code => code.Return()))).Keeps(pointer, 0));
        Assert.False(reader.Keeps(method, 0));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var types = new ArgumentTypeReader();

        Assert.Throws<ArgumentNullException>(() => new CalleeKeptAddressReader(null!, new Intrinsics(), Uses, types));
        Assert.Throws<ArgumentNullException>(() => new CalleeKeptAddressReader(new Bodies(), null!, Uses, types));
        Assert.Throws<ArgumentNullException>(() => new CalleeKeptAddressReader(new Bodies(), new Intrinsics(), null!, types));
        Assert.Throws<ArgumentNullException>(() => new CalleeKeptAddressReader(new Bodies(), new Intrinsics(), Uses, null!));
        Assert.Throws<ArgumentNullException>(() => Keepers(new Bodies()).Keeps(null!, 0));
    }

    private static readonly Dictionary<string, (CilMethodBody[] Bodies, bool Expected)> Cases = new()
    {
        ["reads and writes"] = ([BodyOf(First, static code => code.Argument(0).Argument(0).Read(Count).Write(Count).Return())], false),
        ["a field's address stored"] = ([BodyOf(First, static code => code.Argument(0).Inner(Segment).Set(1).Return())], true),
        ["another argument's address stored"] = ([BodyOf(First, static code => code.Argument(1).Set(1).Return())], false),
        ["a field's address passed to a method that stores an inner one"] = (
            [BodyOf(First, static code => code.Argument(0).Inner(Segment).Call(Second).Return()),
                BodyOf(Second, static code => code.Argument(0).Inner(Start).Set(1).Return())], true),
        ["an address passed to a method that keeps nothing"] = (
            [BodyOf(First, static code => code.Argument(0).Call(Second).Return()), BodyOf(Second, static code => code.Return())], false),
        ["an address passed to a method no one has read"] = ([BodyOf(First, static code => code.Argument(0).Inner(Wide).Call(Second).Return())], true),
        ["the argument replaced"] = ([BodyOf(First, static code => code.Argument(1).Local(CilOperation.StoreArgument, 0).Return())], true),
        ["the argument's own address taken"] =
            ([BodyOf(First, static code => code.Local(CilOperation.LoadArgumentAddress, 0).Drop().Return())], true),
        ["another argument replaced"] = ([BodyOf(First, static code =>
            code.Argument(0).Drop().Argument(1).Local(CilOperation.StoreArgument, 1).Return())], false),
        ["no body"] = ([], true),
    };
}
