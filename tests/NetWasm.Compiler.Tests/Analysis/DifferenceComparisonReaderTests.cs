// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ThreeWayTests;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// A difference of two small integers, as the small types' CompareTo returns, tested against zero tests the two values:
// every such test of a difference of each small type, held in a local or read straight off the stack, runs as the
// original does on the type's edge values. Differences that may wrap, or that a test reads for more than their sign, are
// left alone.
public sealed class DifferenceComparisonReaderTests
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly ImmutableArray<CliValueKind> Locals = [CliValueKind.I4, CliValueKind.I4, CliValueKind.I4];
    private static readonly CilOperation[] Tests =
    [
        CilOperation.Select,
        CilOperation.CompareEqual, CilOperation.CompareGreaterThanSigned, CilOperation.CompareLessThanSigned,
        CilOperation.CompareGreaterThanUnsigned, CilOperation.CompareLessThanUnsigned,
        CilOperation.BranchIfTrue, CilOperation.BranchIfFalse,
        CilOperation.BranchIfEqual, CilOperation.BranchIfNotEqual,
        CilOperation.BranchIfGreaterThanSigned, CilOperation.BranchIfGreaterThanOrEqualSigned,
        CilOperation.BranchIfLessThanSigned, CilOperation.BranchIfLessThanOrEqualSigned,
        CilOperation.BranchIfGreaterThanUnsigned, CilOperation.BranchIfGreaterThanOrEqualUnsigned,
        CilOperation.BranchIfLessThanUnsigned, CilOperation.BranchIfLessThanOrEqualUnsigned,
    ];

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new DifferenceComparisonReader(null!));
        Assert.Throws<ArgumentNullException>(() => new DifferenceComparisonReader(Ranges()).Read([], null!));
    }

    [Theory]
    [InlineData("u1", new[] { 0, 1, 127, 128, 254, 255 })]
    [InlineData("i1", new[] { -128, -127, -1, 0, 1, 127 })]
    [InlineData("u2", new[] { 0, 1, 32767, 32768, 65534, 65535 })]
    [InlineData("char", new[] { 0, 1, 32767, 32768, 65534, 65535 })]
    [InlineData("i2", new[] { -32768, -32767, -1, 0, 1, 32767 })]
    [InlineData("bool", new[] { 0, 1, 2, 255 })]
    public void EveryTestAgainstZeroOfASmallDifferenceTestsTheValues(string type, int[] values)
    {
        var small = CliTypeIdentity.Primitive(type, CliValueKind.I4);
        foreach (var (held, locals) in new[] { (true, false), (true, true), (false, false), (false, true) })
        {
            foreach (var test in Tests)
            {
                var code = new IntegerCode();
                if (locals)
                {
                    code.Arg(0).Store(1).Arg(1).Store(2);
                }
                var x = locals ? static code => code.Load(1) : (Func<IntegerCode, IntegerCode>)(static code => code.Arg(0));
                var y = locals ? static code => code.Load(2) : (Func<IntegerCode, IntegerCode>)(static code => code.Arg(1));
                if (held)
                {
                    y(x(code)).Op(CilOperation.Subtract).Store(0);
                }
                if (test == CilOperation.Select)
                {
                    code.Ld(2).Ld(1);
                }
                if (held)
                {
                    code.Load(0);
                }
                else
                {
                    y(x(code)).Op(CilOperation.Subtract);
                }
                Tested(code, test, 0);
                var body = Typed(code.Body(Locals), small, small);
                var context = $"{type} {(held ? "held" : "direct")} {(locals ? "locals" : "arguments")} {test}";

                var result = Folder().Rewrite(body);

                Assert.False(ReferenceEquals(body, result), context);
                IntegerCode.Validate(result);
                foreach (var a in values)
                {
                    foreach (var b in values)
                    {
                        Assert.True(IntegerCode.Run(body, a, b, 0) == IntegerCode.Run(result, a, b, 0), $"{context} ({a}, {b})");
                    }
                }
                Assert.DoesNotContain(result.Instructions, static instruction =>
                    instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: 0 } });
                Assert.Equal(held ? 1 : 0, result.Instructions.Count(static instruction => instruction.Operation == CilOperation.Subtract));
            }
        }
    }

    // SpanHelpers.BinarySearch with Byte.CompareTo inlined: `c == 0` then `c > 0` become `x != y` then `x <= y`.
    [Fact]
    public void ByteBinarySearchesTestTheirValuesInsteadOfTheirDifference()
    {
        var code = new IntegerCode()
            .Arg(0).Store(1).Arg(1).Store(2)
            .Load(1).Load(2).Op(CilOperation.Subtract).Store(0)
            .Load(0).Go(CilOperation.BranchIfTrue, "unequal")
            .Ld(0).Op(CilOperation.Return)
            .Label("unequal").Load(0).Ld(0).Go(CilOperation.BranchIfLessThanOrEqualSigned, "less")
            .Ld(1).Op(CilOperation.Return)
            .Label("less").Ld(-1).Op(CilOperation.Return);
        var small = CliTypeIdentity.Primitive("u1", CliValueKind.I4);

        var result = Folder().Rewrite(Typed(code.Body(Locals), small, small));

        var store = result.Instructions.ToList().FindIndex(static instruction =>
            instruction is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: 0 } });
        Assert.Equal(
            [
                (CilOperation.LoadLocal, 1), (CilOperation.LoadLocal, 2), (CilOperation.BranchIfNotEqual, -1),
                (CilOperation.LoadInt32, 0), (CilOperation.Return, -1),
                (CilOperation.LoadLocal, 1), (CilOperation.LoadLocal, 2), (CilOperation.BranchIfLessThanOrEqualSigned, -1),
            ],
            result.Instructions.Skip(store + 1).Take(8).Select(static instruction => (instruction.Operation,
                instruction.Operand is CilOperand.Index { Value: var index } ? index :
                instruction.Operand is CilOperand.ConstantI4 { Value: var value } ? value : -1)));
    }

    // A difference of 64-bit values that small integers set is a comparison of them too.
    [Fact]
    public void SixtyFourBitDifferencesOfSmallValuesTestTheValues()
    {
        var small = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
        var int64 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
        var code = new IntegerCode()
            .Arg(0).Op(CilOperation.ConvertInt64).Store(1).Arg(1).Op(CilOperation.ConvertInt64).Store(2)
            .Load(1).Load(2).Op(CilOperation.Subtract).Go(CilOperation.BranchIfTrue, "taken")
            .Ld(1).Op(CilOperation.Return)
            .Label("taken").Ld(2).Op(CilOperation.Return);
        var body = Typed(code.Body([CliValueKind.I4, CliValueKind.I8, CliValueKind.I8]), small, small) with
        {
            LocalSignatureTypes = [Int32, int64, int64],
        };

        var result = Folder().Rewrite(body);

        IntegerCode.Validate(result);
        Assert.Equal(
            [CilOperation.LoadLocal, CilOperation.LoadLocal, CilOperation.BranchIfNotEqual],
            result.Instructions.Skip(6).Take(3).Select(static instruction => instruction.Operation));
    }

    // Tests of more than the sign, differences that may wrap either way, operands other than two loads of two slots,
    // mixed or native-sized kinds, and code control never reaches.
    [Theory]
    [InlineData("against one")]
    [InlineData("against minus one")]
    [InlineData("int operands")]
    [InlineData("small minus int")]
    [InlineData("int minus small")]
    [InlineData("constant operand")]
    [InlineData("computed operand")]
    [InlineData("same operand")]
    [InlineData("mixed kinds")]
    [InlineData("native ints")]
    [InlineData("unreachable")]
    public void DifferencesThatMayNotKeepTheirSignAreKept(string shape)
    {
        var small = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
        var native = CliTypeIdentity.Primitive("i", CliValueKind.NativeInt);
        var (left, right) = (small, small);
        var locals = Locals;
        ImmutableArray<CliTypeIdentity> localTypes = [Int32, small, small];
        var code = new IntegerCode();
        var against = 0;
        switch (shape)
        {
            case "against one" or "against minus one":
                against = shape == "against one" ? 1 : -1;
                code.Arg(0).Arg(1).Op(CilOperation.Subtract);
                break;
            case "int operands":
                (left, right) = (Int32, Int32);
                code.Arg(0).Arg(1).Op(CilOperation.Subtract);
                break;
            case "small minus int":
                right = Int32;
                code.Arg(0).Arg(1).Op(CilOperation.Subtract);
                break;
            case "int minus small":
                left = Int32;
                code.Arg(0).Arg(1).Op(CilOperation.Subtract);
                break;
            case "constant operand":
                code.Arg(0).Ld(5).Op(CilOperation.Subtract);
                break;
            case "computed operand":
                code.Arg(0).Arg(1).Op(CilOperation.BitwiseAnd).Arg(1).Op(CilOperation.Subtract);
                break;
            case "same operand":
                code.Arg(0).Arg(0).Op(CilOperation.Subtract);
                break;
            case "mixed kinds":
                locals = [CliValueKind.I4, CliValueKind.NativeInt, CliValueKind.I4];
                localTypes = [Int32, native, small];
                code.Arg(0).Op(CilOperation.ConvertNativeInt).Store(1).Load(1).Arg(1).Op(CilOperation.Subtract);
                break;
            case "native ints":
                locals = [CliValueKind.I4, CliValueKind.NativeInt, CliValueKind.NativeInt];
                localTypes = [Int32, native, native];
                code.Arg(0).Op(CilOperation.ConvertNativeInt).Store(1).Arg(1).Op(CilOperation.ConvertNativeInt).Store(2)
                    .Load(1).Load(2).Op(CilOperation.Subtract);
                break;
            default:
                code.Ld(1).Op(CilOperation.Return).Arg(0).Arg(1).Op(CilOperation.Subtract);
                break;
        }
        Tested(code, CilOperation.BranchIfGreaterThanSigned, against);
        var body = Typed(code.Body(locals), left, right) with { LocalSignatureTypes = localTypes };
        IntegerCode.Validate(body);

        Assert.Same(body, Folder().Rewrite(body));
    }

    private static void Tested(IntegerCode code, CilOperation test, int against)
    {
        if (test is CilOperation.Select)
        {
            code.Op(CilOperation.Select).Op(CilOperation.Return);
        }
        else if (test.ToString().StartsWith("Compare", StringComparison.Ordinal))
        {
            code.Ld(against).Op(test).Op(CilOperation.Return);
        }
        else
        {
            code.Test(test, against, "taken")
                .Ld(1).Op(CilOperation.Return)
                .Label("taken").Ld(2).Op(CilOperation.Return);
        }
    }

    // The body with its first two parameters, and the locals that copy them, of the types given.
    private static CilMethodBody Typed(CilMethodBody body, CliTypeIdentity left, CliTypeIdentity right) =>
        body with
        {
            Method = body.Method with { Signature = new MethodSignatureModel(Int32, [left, right, Int32]) },
            LocalSignatureTypes = [Int32, left, right],
        };

    private static IntegerRangeAnalysis Ranges() =>
        IntegerRangeAnalysisFactory.Create(new StackEffectResolver(new Calls()), NoDeclaredValueRanges.Instance);

    private static ThreeWayCompareTestFolder Folder()
    {
        var program = new IntegerCode.EmptyProgram();
        return new(new ControlFlowGraphBuilderFactory().Create(),
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program),
            new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()),
            [new SelectChainComparisonReader(), new DifferenceComparisonReader(Ranges())],
            new ThreeWayTestReader(), new ThreeWayTestDecider(new IntegerComparisonOperationDecider()));
    }

    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }
}
