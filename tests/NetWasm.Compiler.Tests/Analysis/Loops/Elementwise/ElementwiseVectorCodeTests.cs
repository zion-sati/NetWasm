// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Elementwise;

public sealed class ElementwiseVectorCodeTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CilInstruction Base = new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0));

    // An array's first element and its index zero-extended; a span's reference and its index extended as the body did,
    // or, as Unsafe.Add of an int does, sign-extended.
    [Theory]
    [InlineData("array", "LoadArgument Call LoadLocal ConvertNativeUInt")]
    [InlineData("span", "LoadArgument LoadLocal ConvertNativeInt")]
    [InlineData("converted span", "LoadArgument LoadLocal ConvertNativeUInt")]
    public void AnAddressIsItsBaseAndIndex(string elements, string expected)
    {
        var code = Code();
        code.Address(Base, 0, Int32, elements switch
        {
            "array" => null,
            "span" => new SpanIndexer(Base, null),
            _ => new SpanIndexer(Base, Base with { Operation = CilOperation.ConvertNativeUInt }),
        });

        Assert.Equal(expected, string.Join(' ', code.Code.Select(static instruction => instruction.Operation)));
    }

    // scale * i: no operation for 1, a shift for a power of two and a multiplication for any other.
    [Theory]
    [InlineData(1, new string[0])]
    [InlineData(4, new[] { "op_LeftShift" })]
    [InlineData(3, new[] { "op_Multiply" })]
    public void TheCounterIsScaledByAShiftWhereOneDoes(int scale, string[] expected)
    {
        var code = Code();
        code.Hoist(new Linear(scale, 0));
        var hoisted = code.Code.Count;
        code.Value(new Linear(scale, 0));

        Assert.Equal(expected, Calls(code.Code[hoisted..]).Where(static name => name is "op_LeftShift" or "op_Multiply"));
        Assert.Equal(scale == 3 ? 1 : 0, Calls(code.Code[..hoisted]).Count(static name => name == nameof(VectorLoopMethod.Broadcast)));
    }

    private static IEnumerable<string> Calls(IEnumerable<CilInstruction> code) => code
        .Select(static instruction => (instruction.Operand as CilOperand.MethodInstance)?.Value.Definition.Name).OfType<string>();

    private static ElementwiseVectorCode Code() => new(new Methods(), CliValueKind.I4,
        ImmutableArray.CreateBuilder<CliValueKind>(), ImmutableArray.CreateBuilder<CliTypeIdentity>(), 0);

    private sealed class Methods : IVectorLoopMethodResolver
    {
        public MethodInstanceModel Resolve(VectorLoopMethod method, CliTypeIdentity lane)
        {
            var signature = MethodSignatureModel.Create(lane);
            var name = method is VectorLoopOperator operation ? operation.Name
                : method == VectorLoopMethod.Broadcast ? nameof(VectorLoopMethod.Broadcast) : "Other";
            return new(new MethodDefinitionModel(new(Assembly, 0x06000002), new(Assembly, 0x02000002), name, true, signature, 0),
                CliTypeIdentity.Named(Assembly, "", "Vectors", isValueType: false), [], signature);
        }
    }
}
