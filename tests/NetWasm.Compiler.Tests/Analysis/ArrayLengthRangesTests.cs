// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static NetWasm.Compiler.Tests.Analysis.Ranges.RangeFixture;

public sealed class ArrayLengthRangesTests
{
    [Fact]
    public void OnlyAnArraysLengthHasOne()
    {
        var body = Body([], [], Code(CilOperation.Return));

        Assert.Equal(R(0, int.MaxValue), ArrayLengthRanges.Instance.Of(body, At(0, CilOperation.LoadArrayLength)));
        foreach (var other in new[] { CilOperation.Call, CilOperation.CallVirtual, CilOperation.LoadField, CilOperation.LoadLocal, CilOperation.ConvertInt32 })
        {
            Assert.Null(ArrayLengthRanges.Instance.Of(body, At(0, other)));
        }
    }

    // The range lasts through a conversion to int; native arithmetic on the length, before one, leaves an int of any value.
    [Fact]
    public void AConvertedLengthKeepsItAndNativeArithmeticDoesNot()
    {
        Assert.Equal("[0,2147483647]", Converted());
        Assert.Equal("[-2147483648,2147483647]", Converted(Code(CilOperation.LoadArgument, 1), Code(CilOperation.ConvertNativeInt), Code(CilOperation.Subtract)));
    }

    private static string Converted(params (CilOperation, CilOperand?)[] between)
    {
        var body = Body([CliTypeIdentity.SzArray(IntType), IntType], [],
            [Code(CilOperation.LoadArgument, 0), Code(CilOperation.LoadArrayLength), .. between, Code(CilOperation.ConvertInt32), Code(CilOperation.Pop), Code(CilOperation.Return)]);
        var pop = body.Instructions[^2].Offset;
        return Show(IntegerRangeAnalysisFactory.Create(new StackEffectResolver(new NoCalls()), ArrayLengthRanges.Instance)
            .StacksAt(Validated(body), new HashSet<int> { pop })[pop]);
    }

    private sealed class NoCalls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }
}
