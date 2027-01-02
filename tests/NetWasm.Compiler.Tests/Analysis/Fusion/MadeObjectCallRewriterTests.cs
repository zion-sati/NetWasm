// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class MadeObjectCallRewriterTests
{
    private const int Asked = 77;

    // The rules are asked where the method makes an object and calls one virtually for an object, in whichever order.
    [Theory]
    [InlineData("makes one and calls", true)]
    [InlineData("calls ahead of making one", true)]
    [InlineData("makes none", false)]
    [InlineData("calls nothing", false)]
    [InlineData("calls directly", false)]
    [InlineData("calls a method that is not virtual", false)]
    [InlineData("calls for a number", false)]
    [InlineData("calls an unknown method", false)]
    public void TheRulesAreAskedWhereACollectionMayBeMadeAndRead(string how, bool asked)
    {
        var called = Calls(isVirtual: how != "calls a method that is not virtual", how == "calls for a number" ? CliValueKind.I4 : CliValueKind.ManagedReference);
        var code = new CilBuilder();
        if (how == "calls ahead of making one") Call(code);
        if (how == "makes none") code.Op(CilOperation.LoadNull);
        else code.Op(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor(1)));
        if (how is not ("calls nothing" or "calls ahead of making one")) Call(code);
        var body = Body(code.Return());

        var written = new MadeObjectCallRewriter(new Methods(how == "calls an unknown method"), new Rules()).Rewrite(body);

        Assert.Equal(asked, written.MaxStack == Asked);
        if (!asked) Assert.Same(body, written);

        void Call(CilBuilder code) => code.Op(how == "calls directly" ? CilOperation.Call : CilOperation.CallVirtual, new CilOperand.MethodInstance(called));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new MadeObjectCallRewriter(null!, new Rules()));
        Assert.Throws<ArgumentNullException>(() => new MadeObjectCallRewriter(new Methods(false), null!));
        Assert.Throws<ArgumentNullException>(() => new MadeObjectCallRewriter(new Methods(false), new Rules()).Rewrite(null!));
    }

    private static MethodInstanceModel Calls(bool isVirtual, CliValueKind returned)
    {
        var method = Method(5, "GetEnumerator", isStatic: false, Pair);
        var signature = method.Signature with { ReturnType = returned };
        return method with { Signature = signature, Definition = method.Definition with { Signature = signature, IsVirtual = isVirtual } };
    }

    private sealed class Methods(bool isUnknown) : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => isUnknown ? null : (instruction.Operand as CilOperand.MethodInstance)?.Value;
    }

    private sealed class Rules : IMethodSpecializer
    {
        public CilMethodBody Rewrite(CilMethodBody body) => body with { MaxStack = Asked };
    }
}
