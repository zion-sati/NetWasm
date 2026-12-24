// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// What an instruction that only computes a number consumes and produces, over the entry stack validated IL gives it.
// The body declares locals int, object; its method is static with arguments whose kinds the scripted reader gives.
public sealed class PureInstructionEffectReaderTests
{
    private const CliValueKind I4 = CliValueKind.I4;
    private const CliValueKind I8 = CliValueKind.I8;
    private const CliValueKind N = CliValueKind.NativeInt;
    private const CliValueKind F4 = CliValueKind.F4;
    private const CliValueKind F8 = CliValueKind.F8;
    private const CliValueKind O = CliValueKind.ManagedReference;
    private const CliValueKind M = CliValueKind.ManagedAddress;

    private static readonly PureInstructionEffectReader Reader = new(new ScriptedArguments());

    // Arithmetic on one kind, or on int32 with a native int, computes a number; a float with a double does not, nor do
    // references. Conversions start from an integer unless they make a float; a shift's count is an int32 or a native
    // int.
    [Theory]
    [InlineData(CilOperation.Add, new[] { I4, I4 }, I4)]
    [InlineData(CilOperation.Add, new[] { I4, N }, N)]
    [InlineData(CilOperation.Add, new[] { N, I4 }, N)]
    [InlineData(CilOperation.Add, new[] { F4, F8 }, null)]
    [InlineData(CilOperation.Add, new[] { I8, I4 }, null)]
    [InlineData(CilOperation.Subtract, new[] { O, O }, null)]
    [InlineData(CilOperation.Multiply, new[] { F8, F8 }, F8)]
    [InlineData(CilOperation.CompareLessThanSigned, new[] { F8, F8 }, I4)]
    [InlineData(CilOperation.CompareLessThanSigned, new[] { F4, F8 }, null)]
    [InlineData(CilOperation.CompareEqual, new[] { M, M }, null)]
    [InlineData(CilOperation.ShiftLeft, new[] { I8, I4 }, I8)]
    [InlineData(CilOperation.ShiftRightSigned, new[] { N, N }, N)]
    [InlineData(CilOperation.ShiftRightUnsigned, new[] { I4, I8 }, null)]
    [InlineData(CilOperation.ShiftLeft, new[] { F8, I4 }, null)]
    [InlineData(CilOperation.BitwiseAnd, new[] { I8, I8 }, I8)]
    [InlineData(CilOperation.BitwiseXor, new[] { F8, F8 }, null)]
    [InlineData(CilOperation.BitwiseOr, new[] { I4, F8 }, null)]
    [InlineData(CilOperation.Negate, new[] { F4 }, F4)]
    [InlineData(CilOperation.Negate, new[] { O }, null)]
    [InlineData(CilOperation.OnesComplement, new[] { N }, N)]
    [InlineData(CilOperation.OnesComplement, new[] { F8 }, null)]
    [InlineData(CilOperation.Select, new[] { F8, F8, I4 }, F8)]
    [InlineData(CilOperation.Select, new[] { F8, F8, I8 }, null)]
    [InlineData(CilOperation.Select, new[] { F8, I8, I4 }, null)]
    [InlineData(CilOperation.ConvertInt32, new[] { F8 }, null)]
    [InlineData(CilOperation.ConvertInt32Unsigned, new[] { I8 }, I4)]
    [InlineData(CilOperation.ConvertInt64, new[] { I4 }, I8)]
    [InlineData(CilOperation.ConvertInt64Unsigned, new[] { N }, I8)]
    [InlineData(CilOperation.ConvertNativeInt, new[] { I4 }, N)]
    [InlineData(CilOperation.ConvertNativeUInt, new[] { F4 }, null)]
    [InlineData(CilOperation.ConvertFloat32, new[] { F8 }, F4)]
    [InlineData(CilOperation.ConvertFloat64, new[] { F4 }, F8)]
    [InlineData(CilOperation.ConvertFloatUnsigned, new[] { I8 }, F8)]
    [InlineData(CilOperation.ConvertFloat64, new[] { O }, null)]
    public void ArithmeticComputesANumber(CilOperation operation, CliValueKind[] entry, CliValueKind? result)
    {
        var effect = Reader.Read(Body(), new CilInstruction(0, 1, operation, new CilOperand.None()), [.. entry], null);

        Assert.Equal(result, effect?.Result);
        Assert.Equal(result is null ? null : entry.Length, effect?.Pops);
    }

    // A division or remainder computes a number only when its divisor is a known constant that cannot trap: not 0,
    // and not -1 when signed.
    [Theory]
    [InlineData(CilOperation.Remainder, 2L, true)]
    [InlineData(CilOperation.Remainder, -1L, false)]
    [InlineData(CilOperation.Divide, 0L, false)]
    [InlineData(CilOperation.Divide, long.MinValue, true)]
    [InlineData(CilOperation.RemainderUnsigned, -1L, true)]
    [InlineData(CilOperation.DivideUnsigned, 0L, false)]
    [InlineData(CilOperation.DivideUnsigned, 4294967295L, true)]
    public void ADivisionByAConstantThatCannotTrapComputesANumber(CilOperation operation, long divisor, bool computes)
    {
        var instruction = new CilInstruction(1, 2, operation, new CilOperand.None());

        Assert.Equal(computes ? I8 : null, Reader.Read(Body(), instruction, [I8, I8], divisor)?.Result);
        Assert.Equal(computes ? I4 : null, Reader.Read(Body(), instruction, [I4, I4], divisor)?.Result);
        // Without a known divisor it may trap; floating-point division never traps, but it is not one of these.
        Assert.Null(Reader.Read(Body(), instruction, [I4, I4], null));
        Assert.Null(Reader.Read(Body(), instruction, [F8, F8], divisor));
        Assert.Null(Reader.Read(Body(), instruction, [F8, I4], divisor));
    }

    // conv.* names its width: native, 64-bit or narrower; a checked conversion may trap.
    [Theory]
    [InlineData(true, 32, false, N)]
    [InlineData(false, 64, false, I8)]
    [InlineData(false, 16, false, I4)]
    [InlineData(false, 16, true, null)]
    public void AConversionMakesTheWidthItNames(bool native, int bitWidth, bool @checked, CliValueKind? result)
    {
        var conversion = new CilOperand.NumericConversion(bitWidth, DestinationUnsigned: false, @checked,
            SourceUnsigned: false, native);

        var effect = Reader.Read(Body(), new CilInstruction(0, 1, CilOperation.ConvertNumeric, conversion), [I4], null);

        Assert.Equal(result is null ? null : (1, result.Value), effect);
    }

    // Constants push their kind; a local or argument pushes its declared kind when that is a number.
    [Theory]
    [InlineData(CilOperation.LoadInt32, 0, I4)]
    [InlineData(CilOperation.LoadInt64, 0, I8)]
    [InlineData(CilOperation.LoadFloat32, 0, F4)]
    [InlineData(CilOperation.LoadFloat64, 0, F8)]
    [InlineData(CilOperation.LoadLocal, 0, I4)]
    [InlineData(CilOperation.LoadLocal, 1, null)]
    [InlineData(CilOperation.LoadLocal, 2, null)]
    [InlineData(CilOperation.LoadArgument, 0, F8)]
    [InlineData(CilOperation.LoadArgument, 1, null)]
    [InlineData(CilOperation.LoadArgument, 2, null)]
    public void ALoadPushesItsKind(CilOperation operation, int index, CliValueKind? result)
    {
        CilOperand operand = operation is CilOperation.LoadLocal or CilOperation.LoadArgument
            ? new CilOperand.Index(index)
            : new CilOperand.None();

        var effect = Reader.Read(Body(), new CilInstruction(0, 1, operation, operand), [], null);

        Assert.Equal(result is null ? null : (0, result.Value), effect);
    }

    // Anything that reads memory, calls or makes a reference is not a computed number.
    [Theory]
    [InlineData(CilOperation.LoadField)]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.LoadNull)]
    public void AnythingElseIsNoNumber(CilOperation operation) =>
        Assert.Null(Reader.Read(Body(), new CilInstruction(0, 1, operation, new CilOperand.None()), [O], null));

    [Fact]
    public void RejectsMissingCollaboratorsAndInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new PureInstructionEffectReader(null!));
        var load = new CilInstruction(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(1));
        Assert.Throws<ArgumentNullException>(() => Reader.Read(null!, load, [], null));
        Assert.Throws<ArgumentNullException>(() => Reader.Read(Body(), null!, [], null));
    }

    // Argument 0 is a double, argument 1 an object, any other index is outside the signature.
    private sealed class ScriptedArguments : IArgumentKindReader
    {
        public CliValueKind? Read(CilMethodBody body, int index) => index switch
        {
            0 => F8,
            1 => O,
            _ => null,
        };
    }

    private static CilMethodBody Body()
    {
        var assembly = new AssemblyIdentity("Effects");
        var definition = new MethodDefinitionModel(new(assembly, 0x06000001), new(assembly, 0x02000001), "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1);
        return new CilMethodBody(definition, 2, [I4, O], []);
    }
}
