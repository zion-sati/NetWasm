// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Generations;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Generations;

// The constructor call a constructor makes with its own this before anything in it can collect.
public sealed class YoungConstructorChainReaderTests
{
    private static readonly CliTypeIdentity Class = CliTypeIdentity.Named(Assembly, "Fixture", "Class", isValueType: false);
    private static readonly CliTypeIdentity Base = CliTypeIdentity.Named(Assembly, "Fixture", "Base", isValueType: false);
    private static readonly MethodInstanceModel Own = Constructor(Class, 0).Value;
    private static readonly CilOperand.MethodInstance Chained = Constructor(Base, 1);

    [Fact]
    public void ACallOfAConstructorOnThisIsAChain()
    {
        var chain = Assert.Single(Read(This(0), Number(1), Call(2), I(3, CilOperation.Return)));

        Assert.Equal((2, Chained.Value), chain);
    }

    // A duplicated this is this; fields and arithmetic before the call are followed.
    [Fact]
    public void ThisIsFollowedThroughTheStack()
    {
        CilInstruction[] code =
        [
            This(0), I(1, CilOperation.Duplicate), Number(2), I(3, CilOperation.StoreField), Number(4), Number(5), I(6, CilOperation.Add),
            Call(7), I(8, CilOperation.Return),
        ];

        Assert.Equal([7], Read(code).Select(static chain => chain.Index));
    }

    [Theory]
    [InlineData("another object")]
    [InlineData("another method first")]
    [InlineData("a branch first")]
    [InlineData("an allocation first")]
    [InlineData("an unknown effect first")]
    [InlineData("too few arguments")]
    [InlineData("nothing to duplicate")]
    [InlineData("a pop of an empty stack")]
    public void NothingElseIsAChain(string shape) => Assert.Empty(Read(shape switch
    {
        "another object" => [I(0, CilOperation.LoadNull), Number(1), Call(2), I(3, CilOperation.Return)],
        "another method first" => [I(0, CilOperation.Call, Of(Instance("Other", isStatic: true))), This(1), Number(2), Call(3), I(4, CilOperation.Return)],
        "a branch first" => [Number(0), I(1, CilOperation.BranchIfTrue, Target(2)), This(2), Number(3), Call(4), I(5, CilOperation.Return)],
        "an allocation first" => [I(0, CilOperation.Box), This(1), Number(2), Call(3), I(4, CilOperation.Return)],
        "too few arguments" => [This(0), Call(1), I(2, CilOperation.Return)],
        "nothing to duplicate" => [I(0, CilOperation.Duplicate), This(1), Number(2), Call(3), I(4, CilOperation.Return)],
        "a pop of an empty stack" => [I(0, CilOperation.Pop), This(1), Number(2), Call(3), I(4, CilOperation.Return)],
        _ => [I(0, CilOperation.Return)],
    }));

    // Its this may not be the object it started with.
    [Theory]
    [InlineData("region")]
    [InlineData("store")]
    [InlineData("address")]
    [InlineData("method")]
    [InlineData("other argument")]
    public void AConstructorThatMayChangeItsThisChainsToNone(string shape)
    {
        CilInstruction[] chain = [This(0), Number(1), Call(2), I(3, CilOperation.Return)];
        var body = Body([], shape switch
        {
            "store" => [.. chain, I(4, CilOperation.StoreArgument, Local(0))],
            "address" => [.. chain, I(4, CilOperation.LoadArgumentAddress, Local(0))],
            "other argument" => [.. chain, I(4, CilOperation.StoreArgument, Local(1))],
            _ => chain,
        });
        if (shape == "region") body = body with { ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 3, 3, 1, null, null)] };
        var method = shape == "method" ? Instance(Method("NoConstructor", 0, isStatic: false), Class) : Own;

        Assert.Equal(shape == "other argument" ? 1 : 0, new YoungConstructorChainReader().Read(method, body).Count());
    }

    // It proves no constructor's object young, so what a constructor calls first is nothing an edit must keep.
    [Fact]
    public void AHotReloadBuildKeepsNoChain()
    {
        var chains = new NoYoungConstructorChains();
        var body = Body([], [This(0), Number(1), Call(2), I(3, CilOperation.Return)]);

        Assert.Empty(chains.Read(Own, body));
        Assert.Throws<ArgumentNullException>("method", () => chains.Read(null!, body));
        Assert.Throws<ArgumentNullException>("body", () => chains.Read(Own, null!));
    }

    private static CilInstruction This(int offset) => I(offset, CilOperation.LoadArgument, Local(0));

    private static CilInstruction Number(int offset) => I(offset, CilOperation.LoadInt32, new CilOperand.ConstantI4(1));

    private static CilInstruction Call(int offset) => I(offset, CilOperation.Call, Chained);

    private static (int Index, MethodInstanceModel Target)[] Read(params CilInstruction[] code) =>
        [.. new YoungConstructorChainReader().Read(Own, Body([], code))];
}
