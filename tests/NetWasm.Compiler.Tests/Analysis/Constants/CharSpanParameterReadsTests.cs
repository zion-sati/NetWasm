// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// The scalarized copy of a span parameter (ldarga; dup; ldfld; stloc; ldfld) reads _length first or second; scalar
// replacement writes _reference first, so a copy that reads _length first, or reads it in neither load, is IL the
// compiler does not write. ConstantArgumentProgramReducerTests covers the shapes it does.
public sealed class CharSpanParameterReadsTests
{
    private static readonly AssemblyIdentity Core = new("NetWasm.CoreLib");
    private static readonly CliTypeIdentity Span = CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(Core, "System", "ReadOnlySpan`1", true), [CliTypeIdentity.Primitive("char", CliValueKind.I4)]);

    [Theory]
    [InlineData("_reference", "_length", 4)]
    [InlineData("_length", "_reference", 2)]
    [InlineData("_reference", "_reference", null)]
    public void AScalarizedCopyReadsItsLengthFromTheLoadThatNamesIt(string first, string second, int? expected)
    {
        ImmutableArray<CilInstruction> instructions =
        [
            Instruction(0, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
            Instruction(1, CilOperation.Duplicate),
            Instruction(2, CilOperation.LoadField, Field(first)),
            Instruction(3, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(4, CilOperation.LoadField, Field(second)),
            Instruction(5, CilOperation.Return),
        ];

        Assert.Equal(expected, CharSpanParameterReads.LengthLoad(instructions, 0));
    }

    private static CilOperand.FieldInstance Field(string name)
    {
        var definition = new FieldDefinitionModel(new(Core, name == "_length" ? 0x04000002 : 0x04000001), new(Core, 0x02000001), name,
            CliValueKind.I4, false);
        return new(new FieldInstanceModel(definition, Span, CliTypeIdentity.Primitive("i4", CliValueKind.I4)));
    }

    private static CilInstruction Instruction(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());
}
