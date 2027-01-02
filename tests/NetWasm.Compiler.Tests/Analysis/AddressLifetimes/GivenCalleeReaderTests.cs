// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.AddressLifetimes;

using static AddressLifetimesKit;

public sealed class GivenCalleeReaderTests
{
    private static readonly GivenCalleeReader Reader = new(Carriers, Called, Given);
    private static readonly MethodInstanceModel Takes = Method(20, Void, [Int32, To(Int32)]);
    private static readonly MethodInstanceModel TakesView = Method(21, Void, [View]);
    private static readonly MethodInstanceModel TakesNumber = Method(22, Void, [Int32], Owner);
    private static readonly MethodInstanceModel TakesNative = Method(23, Void, [Native]);
    private static readonly MethodInstanceModel Create = Constructor(24, To(Int32));
    private static readonly MethodInstanceModel CreateDefault = Constructor(25, Int32);
    private static readonly MethodInstanceModel VirtualTakes = Method(26, Void, [To(Int32)], Owner);

    public static TheoryData<string> Shapes() => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Shapes))]
    public void ReadsWhichMethodIsGivenAnAddress(string shape)
    {
        var (write, at, expected) = Cases[shape];
        var code = Code(Method(1, Void, [To(Int32), View]), code => write(code).Op(CilOperation.Return));

        var known = Reader.TryRead(code, at, out var callee);

        Assert.Equal(expected, !known ? "unknown" : callee is not { } given ? "none" : given.Callee.Definition.Name + (given.Constructed ? " new" : ""));
    }

    [Fact]
    public void ACallThroughAPointerOrOfAMethodNobodyKnowsIsUnknown()
    {
        var code = Code(Method(1, Void, []), static code => code.Op(CilOperation.Return));

        Assert.All((CilOperation[])[CilOperation.CallIndirect, CilOperation.Call], operation =>
            Assert.False(Reader.TryRead(code with { Block = [new(0, 1, operation, new CilOperand.None())] }, 0, out _)));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new GivenCalleeReader(null!, Called, Given));
        Assert.Throws<ArgumentNullException>(() => new GivenCalleeReader(Carriers, null!, Given));
        Assert.Throws<ArgumentNullException>(() => new GivenCalleeReader(Carriers, Called, null!));
        Assert.Throws<ArgumentNullException>(() => Reader.TryRead(null!, 0, out _));
    }

    private static readonly Dictionary<string, (Func<CilBuilder, CilBuilder> Write, int At, string Expected)> Cases = new()
    {
        ["no call"] = (static code => code.Argument(0).Drop(), 1, "none"),
        ["an address"] = (static code => code.Int(1).Argument(0).Call(Takes), 2, "M20"),
        ["a ref struct"] = (static code => code.Argument(1).Call(TakesView), 1, "M21"),
        ["a number"] = (static code => code.Op(CilOperation.LoadNull).Int(1).Call(TakesNumber), 2, "none"),
        ["a number, virtually"] = (static code => code.Op(CilOperation.LoadNull).Int(1).Call(TakesNumber, CilOperation.CallVirtual), 2, "none"),
        ["an address, virtually"] = (static code => code.Op(CilOperation.LoadNull).Argument(0).Call(VirtualTakes, CilOperation.CallVirtual), 2, "unknown"),
        ["an address, by a prefixed call"] = (static code => code.Int(1).Argument(0).Typed(CilOperation.Constrained, Cell).Call(Takes), 3, "unknown"),
        ["an address as a native int"] = (static code => code.Argument(0).Call(TakesNative), 1, "unknown"),
        ["an address, for a new object"] = (static code => code.Argument(0).Call(Create, CilOperation.NewObject).Set(ViewLocal), 1, ".ctor new"),
        ["a number, for a new object"] = (static code => code.Int(1).Call(CreateDefault, CilOperation.NewObject).Set(ViewLocal), 1, "none"),
        ["an object's own address"] = (static code => code.Of(ViewLocal).Int(1).Call(CreateDefault), 2, ".ctor"),
    };
}
