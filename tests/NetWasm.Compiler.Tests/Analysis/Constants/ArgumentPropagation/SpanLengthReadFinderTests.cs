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

public sealed class SpanLengthReadFinderTests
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

    private static CilInstruction Length(int offset) => Field(offset, "_length");

    private static CilInstruction Field(int offset, string name) => Instruction(offset, CilOperation.LoadField, new CilOperand.FieldInstance(
        new FieldInstanceModel(new FieldDefinitionModel(new(Assembly, 0x04000001), TypeKey, name, CliValueKind.I4, false), Span,
            CliTypeIdentity.Primitive("int32", CliValueKind.I4))));

    private static IReadOnlyDictionary<int, CilInstruction> Find(ScalarConstant? known, params CilInstruction[] instructions)
    {
        var finder = new SpanLengthReadFinder(new SpanPropertyReadReader(new MethodFacts()), new SpanFieldReadReader(), new BranchTargetFinder());
        return finder.Find([.. instructions], 0, [known]);
    }

    private static CilInstruction Address(int offset, int argument = 0) => At(offset, CilOperation.LoadArgumentAddress, argument);

    [Theory]
    [InlineData("get_Length", 0, 0)]
    [InlineData("get_IsEmpty", 0, 1)]
    [InlineData("get_Length", 3, 3)]
    [InlineData("get_IsEmpty", 3, 0)]
    public void AnswersAPropertyReadOfASpanOfAKnownLength(string property, int length, int value)
    {
        var found = Find(new ScalarConstant.SpanLength(length), Address(0), Read(1, property), Instruction(2, CilOperation.Return));

        Assert.Equal(CilOperation.Nop, found[0].Operation);
        Assert.Equal(new CilOperand.ConstantI4(value), found[1].Operand);
        Assert.Equal(2, found.Count);
    }

    [Fact]
    public void FindsTheLengthLoadsNoBranchEnters()
    {
        var found = Find(new ScalarConstant.SpanLength(3), Address(0), Length(1), Address(2, 5), Length(3),
            Address(4), Length(5), Branch(6, CilOperation.Branch, 5));

        Assert.Equal([0, 1], found.Keys.Order());
        Assert.Equal(CilOperation.Nop, found[0].Operation);
        Assert.Equal(new CilOperand.ConstantI4(3), found[1].Operand);
    }

    // ldarga; dup; ldfld; stloc; ldfld: the dup goes with the length's load, so the address has one reader and no pop.
    [Theory]
    [InlineData("_reference", "_length", 4)]
    [InlineData("_length", "_reference", 2)]
    public void AScalarizedCopysLengthTakesItsAddressAlong(string first, string second, int load)
    {
        var found = Find(new ScalarConstant.SpanLength(3), Address(0), Instruction(1, CilOperation.Duplicate), Field(2, first),
            At(3, CilOperation.StoreLocal, 0), Field(4, second), At(5, CilOperation.StoreLocal, 1), Instruction(6, CilOperation.Return));

        Assert.Equal([1, load], found.Keys.Order());
        Assert.Equal(CilOperation.Nop, found[1].Operation);
        Assert.Equal(new CilOperand.ConstantI4(3), found[load].Operand);
    }

    // `(first ? ref a : ref b).Length` reads either span at one call.
    [Fact]
    public void LeavesAPropertyReadABranchEnters()
    {
        var found = Find(new ScalarConstant.SpanLength(3), Address(0, 1), Branch(1, CilOperation.Branch, 3), Address(2), Read(3, "get_Length"));

        Assert.Empty(found);
    }

    [Fact]
    public void AnswersAPropertyReadPastANop()
    {
        var found = Find(new ScalarConstant.SpanLength(3), Address(0), Instruction(1, CilOperation.Nop), Read(2, "get_Length"));

        Assert.Equal([0, 2], found.Keys.Order());
        Assert.Equal(new CilOperand.ConstantI4(3), found[2].Operand);
    }

    [Fact]
    public void LeavesASpanOfAnUnknownLength()
    {
        var found = Find(null, Address(0), Read(1, "get_Length"), Address(2), Length(3));

        Assert.Empty(found);
        Assert.Empty(Find(new ScalarConstant.SpanLength(3), At(0, CilOperation.LoadArgument, 0), Instruction(1, CilOperation.Return)));
        Assert.Throws<ArgumentNullException>(() => new SpanLengthReadFinder(null!, new SpanFieldReadReader(), new BranchTargetFinder()));
        var properties = new SpanPropertyReadReader(new MethodFacts());
        Assert.Throws<ArgumentNullException>(() => new SpanLengthReadFinder(properties, null!, new BranchTargetFinder()));
        Assert.Throws<ArgumentNullException>(() => new SpanLengthReadFinder(properties, new SpanFieldReadReader(), null!));
    }
}
