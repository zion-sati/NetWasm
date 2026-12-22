// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.Analysis.Constants.SpanParameters;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static ConstantRewriteTestSupport;
using static PropagationFixtures;

public sealed class EmptySpanReadFinderTests
{
    private static readonly CliTypeIdentity Span = CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(new AssemblyIdentity("NetWasm.CoreLib"), "System", "ReadOnlySpan`1", true),
        [CliTypeIdentity.Primitive("char", CliValueKind.I4)]);

    private static CilInstruction Read(int offset, string property)
    {
        var read = Static(9) with { DeclaringType = Span };
        read = read with { Definition = read.Definition with { Name = property } };
        return Instruction(offset, CilOperation.Call, new CilOperand.MethodInstance(read));
    }

    private static CilInstruction Length(int offset) => Instruction(offset, CilOperation.LoadField, new CilOperand.FieldInstance(
        new FieldInstanceModel(new FieldDefinitionModel(new(Assembly, 0x04000001), TypeKey, "_length", CliValueKind.I4, false), Span,
            CliTypeIdentity.Primitive("int32", CliValueKind.I4))));

    private static EmptySpanReads Find(ScalarConstant? known, params CilInstruction[] instructions)
    {
        var finder = new EmptySpanReadFinder(new SpanPropertyReadReader(new MethodFacts()), new SpanFieldReadReader(), new BranchTargetFinder());
        return finder.Find([.. instructions], 0, [known]);
    }

    private static CilInstruction Address(int offset, int argument = 0) => At(offset, CilOperation.LoadArgumentAddress, argument);

    [Theory]
    [InlineData("get_Length", 0)]
    [InlineData("get_IsEmpty", 1)]
    public void AnswersAPropertyReadOfAnEmptySpan(string property, int value)
    {
        var found = Find(new ScalarConstant.EmptySpan(), Address(0), Read(1, property), Instruction(2, CilOperation.Return));

        Assert.Equal(CilOperation.Nop, found.Replacements[0].Operation);
        Assert.Equal(new CilOperand.ConstantI4(value), found.Replacements[1].Operand);
        Assert.Equal(2, found.Replacements.Count);
        Assert.Empty(found.LengthLoads);
    }

    [Fact]
    public void FindsTheLengthLoadsNoBranchEnters()
    {
        var found = Find(new ScalarConstant.EmptySpan(), Address(0), Length(1), Address(2, 5), Length(3),
            Address(4), Length(5), Branch(6, CilOperation.Branch, 5));

        Assert.Equal([1], found.LengthLoads);
        Assert.Empty(found.Replacements);
    }

    [Fact]
    public void LeavesASpanNotKnownEmpty()
    {
        var found = Find(null, Address(0), Read(1, "get_Length"), Address(2), Length(3));

        Assert.Empty(found.Replacements);
        Assert.Empty(found.LengthLoads);
        Assert.Empty(Find(new ScalarConstant.EmptySpan(), At(0, CilOperation.LoadArgument, 0), Instruction(1, CilOperation.Return)).Replacements);
        Assert.Throws<ArgumentNullException>(() => new EmptySpanReadFinder(null!, new SpanFieldReadReader(), new BranchTargetFinder()));
    }
}
