// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

public sealed class ConstructedTypeLookupReaderTests
{
    private static readonly CliTypeIdentity Definition = Named("Box`1");
    private static readonly CilOperand Lookup = new CilOperand.MethodInstance(Method("System.Type", "FindConstructedType", 1));

    private static readonly CilInstruction Arguments = Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0));
    private static readonly CilInstruction Token = Instruction(1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Definition));
    private static readonly CilInstruction Materialize = Instruction(2, CilOperation.MaterializeType, new CilOperand.TypeIdentity(Definition));

    private readonly ConstructedTypeLookupReader _reader = new(new NonFallthroughEntryFinder());

    [Fact]
    public void ATypeofRightBeforeTheCallNamesTheDefinition() =>
        Assert.Equal(Definition, _reader.Read(Body(Arguments, Token, Materialize, Instruction(3, CilOperation.Call, Lookup)), 3));

    [Fact]
    public void InstructionsThatDoNothingMayComeBetween() =>
        Assert.Equal(Definition, _reader.Read(Body(Arguments, Token, Materialize with { Offset = 3 },
            Instruction(4, CilOperation.Nop), Instruction(5, CilOperation.Call, Lookup)), 4));

    // Whatever the definition comes from, a value the body didn't make with a typeof there can be any definition.
    [Theory]
    [InlineData(CilOperation.LoadArgument)]
    [InlineData(CilOperation.LoadLocal)]
    [InlineData(CilOperation.LoadStaticField)]
    [InlineData(CilOperation.LoadArrayElementReference)]
    [InlineData(CilOperation.GetObjectType)]
    public void AnyOtherValueIsUnknown(CilOperation operation) =>
        Assert.Null(_reader.Read(Body(Arguments, Token, Instruction(2, operation), Instruction(3, CilOperation.Call, Lookup)), 3));

    [Fact]
    public void AHandleTheBodyDidNotJustLoadIsUnknown() =>
        Assert.Null(_reader.Read(Body(Arguments, Instruction(1, CilOperation.LoadLocal), Materialize with { Operand = new CilOperand.None() },
            Instruction(3, CilOperation.Call, Lookup)), 3));

    [Fact]
    public void ABodyTooShortForATypeofIsUnknown()
    {
        Assert.Null(_reader.Read(Body(Instruction(0, CilOperation.Call, Lookup)), 0));
        Assert.Null(_reader.Read(Body(Materialize, Instruction(3, CilOperation.Call, Lookup)), 1));
    }

    // `c ? typeof(A<>) : typeof(B<>)` joins at the call; a branch may also go between the handle and the typeof.
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void AJoinIsUnknown(int target) =>
        Assert.Null(_reader.Read(Body(Instruction(0, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(target)),
            Token, Materialize, Instruction(3, CilOperation.Call, Lookup)), 3));

    [Fact]
    public void ABranchToTheTypeofItselfLeavesItNamed() =>
        Assert.Equal(Definition, _reader.Read(Body(Instruction(0, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(1)),
            Token, Materialize, Instruction(3, CilOperation.Call, Lookup)), 3));

    // A pointer to the lookup can be called with any definition.
    [Fact]
    public void ALoadOfTheLookupsAddressIsUnknown() =>
        Assert.Null(_reader.Read(Body(Arguments, Token, Materialize, Instruction(3, CilOperation.LoadFunction, Lookup)), 3));

    [Fact]
    public void AnInstantiationIsNoDefinition()
    {
        var closed = new CilOperand.TypeIdentity(CliTypeIdentity.GenericInstantiation(Definition, [Named("X")]));

        Assert.Null(_reader.Read(Body(Arguments, Token with { Operand = closed }, Materialize with { Operand = closed },
            Instruction(3, CilOperation.Call, Lookup)), 3));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new ConstructedTypeLookupReader(null!));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!, 0));
    }
}
