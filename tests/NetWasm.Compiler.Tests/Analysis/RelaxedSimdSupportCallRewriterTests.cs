// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// CoreLib's RelaxedSimd.IsSupported is the build's own setting; every other call is left alone.
public sealed class RelaxedSimdSupportCallRewriterTests
{
    private const string RelaxedSimdType = "System.Runtime.Intrinsics.Wasm.RelaxedSimd";
    private static readonly AssemblyIdentity CoreLib = new(CoreLibrary.Name);
    private static readonly MethodDefinitionModel Caller = new(
        new(CoreLib, 0x06000001), new(CoreLib, 0x02000001), "FusedMultiplyAdd", IsStatic: true,
        MethodSignatureModel.Create(CliValueKind.Void), 1);

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void TheSupportQueryIsTheBuildsSetting(bool relaxedSimd, int answer)
    {
        var rewritten = Rewriter(Target(), relaxedSimd: relaxedSimd).Rewrite(Body(CilOperation.Call));

        Assert.Equal(CilOperation.LoadInt32, rewritten.Instructions[0].Operation);
        Assert.Equal(answer, Assert.IsType<CilOperand.ConstantI4>(rewritten.Instructions[0].Operand).Value);
        Assert.Equal(CilOperation.Return, rewritten.Instructions[1].Operation);
    }

    [Fact]
    public void AnotherMemberTypeOrAssemblyIsLeftAlone()
    {
        AssertUnchanged(Rewriter(Target(name: "get_IsHardwareAccelerated")));
        AssertUnchanged(Rewriter(Target(isStatic: false)));
        AssertUnchanged(Rewriter(Target(), type: "System.Runtime.Intrinsics.Vector128"));
        AssertUnchanged(Rewriter(Target(assembly: new AssemblyIdentity("Program"))));
        AssertUnchanged(Rewriter(null));
    }

    [Fact]
    public void OnlyACallIsRead()
    {
        var body = Body(CilOperation.CallVirtual);

        Assert.Same(body, Rewriter(Target()).Rewrite(body));
        Assert.Throws<ArgumentNullException>(() => Rewriter(Target()).Rewrite(null!));
    }

    private static void AssertUnchanged(RelaxedSimdSupportCallRewriter rewriter)
    {
        var body = Body(CilOperation.Call);
        Assert.Same(body, rewriter.Rewrite(body));
    }

    private static RelaxedSimdSupportCallRewriter Rewriter(MethodInstanceModel? target, string type = RelaxedSimdType,
        bool relaxedSimd = true) => new(new FixedMethodResolver(target), new Symbols(type), relaxedSimd);

    private static MethodInstanceModel Target(string name = "get_IsSupported", bool isStatic = true, AssemblyIdentity? assembly = null)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4);
        return new(new(new(CoreLib, 0x06000002), new(assembly ?? CoreLib, 0x02000002), name, isStatic, signature, 0),
            CliTypeIdentity.Named(CoreLib, "System.Runtime.Intrinsics.Wasm", "RelaxedSimd", isValueType: false), [], signature);
    }

    private static CilMethodBody Body(CilOperation operation) => new(Caller, 1, [],
    [
        new(0, 1, operation, new CilOperand.None()),
        new(1, 2, CilOperation.Return, new CilOperand.None()),
    ]);

    private sealed class FixedMethodResolver(MethodInstanceModel? target) : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => target;
    }

    private sealed class Symbols(string name) : ISymbolFormatter
    {
        public string Format(EntityKey key) => name;
        public string Format(MethodDefinitionModel method) => name;
    }
}
