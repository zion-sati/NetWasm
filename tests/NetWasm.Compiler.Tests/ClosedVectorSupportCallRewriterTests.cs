// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// IsSupported of a vector of a closed type folds to whether vectors have lanes for the type.
public sealed class ClosedVectorSupportCallRewriterTests
{
    private const string Intrinsics = "System.Runtime.Intrinsics";
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly AssemblyIdentity CoreLib = new(CoreLibrary.Name);
    private static readonly CliTypeIdentity Single = CliTypeIdentity.Primitive("f4", CliValueKind.F4);
    private static readonly CliTypeIdentity Character = CliTypeIdentity.Primitive("char", CliValueKind.I4);

    [Theory]
    [InlineData(Intrinsics, "Vector64`1")]
    [InlineData(Intrinsics, "Vector128`1")]
    [InlineData(Intrinsics, "Vector256`1")]
    [InlineData(Intrinsics, "Vector512`1")]
    [InlineData("System.Numerics", "Vector`1")]
    public void AClosedTypeIsAnswered(string space, string name)
    {
        Assert.Equal(new CilOperand.ConstantI4(1), Rewrite(Vector(CoreLib, space, name, Single)).Instructions[0].Operand);
        Assert.Equal(new CilOperand.ConstantI4(0), Rewrite(Vector(CoreLib, space, name, Character)).Instructions[0].Operand);
    }

    [Fact]
    public void EverythingElseStays()
    {
        AssertStays(Body(Vector(CoreLib, Intrinsics, "Vector128`1", CliTypeIdentity.GenericParameter(method: false, 0))));
        AssertStays(Body(Vector(Assembly, Intrinsics, "Vector128`1", Single)));
        AssertStays(Body(CliTypeIdentity.Named(CoreLib, Intrinsics, "Vector128", isValueType: false)));
        AssertStays(Body(Vector(CoreLib, Intrinsics, "Vector128`1", Single), "get_Count"));
        AssertStays(Body(Vector(CoreLib, Intrinsics, "Vector128`1", Single), isStatic: false));
        AssertStays(Body(null));
    }

    [Fact]
    public void ItNeedsItsReaderAndABody()
    {
        Assert.Throws<ArgumentNullException>("calledMethods", () => new ClosedVectorSupportCallRewriter(null!));
        Assert.Throws<ArgumentNullException>("body", () => Rewriter().Rewrite(null!));
    }

    private static void AssertStays(CilMethodBody body) => Assert.Same(body, Rewriter().Rewrite(body));

    private static CilMethodBody Rewrite(CliTypeIdentity type) => Rewriter().Rewrite(Body(type));

    private static ClosedVectorSupportCallRewriter Rewriter() => new(new OperandCalledMethodResolver());

    private static CliTypeIdentity Vector(AssemblyIdentity assembly, string space, string name, CliTypeIdentity element) =>
        CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(assembly, space, name, isValueType: true), [element]);

    private static CilMethodBody Body(CliTypeIdentity? type, string name = "get_IsSupported", bool isStatic = true)
    {
        var signature = MethodSignatureModel.Create(CliTypeIdentity.Primitive("bool", CliValueKind.I4));
        CilOperand operand = type is null ? new CilOperand.None() : new CilOperand.MethodInstance(new(
            new(new(Assembly, 0x06000001), new(Assembly, 0x02000001), name, isStatic, signature, 1), type, [], signature));
        var caller = new MethodDefinitionModel(new(Assembly, 0x06000002), new(Assembly, 0x02000002), "Run", true, signature, 1);
        return new(caller, 1, [],
        [
            new(0, 1, CilOperation.Call, operand),
            new(1, 2, CilOperation.Return, new CilOperand.None()),
        ]);
    }

    private sealed class OperandCalledMethodResolver : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance method ? method.Value : null;
    }
}
