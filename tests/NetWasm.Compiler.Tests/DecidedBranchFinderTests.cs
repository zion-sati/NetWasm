// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

using static SwitchDecidedBodies;

// A static, parameterless Boolean call the feature switches answer, then a forward branch on it, goes on where the
// answer sends it: the branch's target when it is taken, the instruction after it when it falls through. Anything else
// decides nothing.
public sealed class DecidedBranchFinderTests
{
    // Offsets are indices. The call at 0 answers the switch; the branch at 2, past a nop, jumps to 5.
    [Theory]
    [InlineData(true, CilOperation.BranchIfTrue, 5)]
    [InlineData(false, CilOperation.BranchIfFalse, 5)]
    [InlineData(false, CilOperation.BranchIfTrue, 3)]
    [InlineData(true, CilOperation.BranchIfFalse, 3)]
    public void ADecidedBranchGoesOnWhereTheAnswerSendsIt(bool value, CilOperation branch, int expected)
    {
        var body = Body(Call(), Nop(), Branch(branch, 5), Load(1), Return(), Load(2), Return());

        Assert.Equal(expected, Finder(value).Find(body.Instructions, Indices(body), 0));
    }

    public static TheoryData<string, CilInstruction[]> Undecided => new()
    {
        { "an unknown switch", [Call(Method("Unknown")), Branch(CilOperation.BranchIfTrue, 3), Load(1), Return()] },
        { "an unresolved call", [Instruction(CilOperation.Call), Branch(CilOperation.BranchIfTrue, 3), Load(1), Return()] },
        { "a virtual call", [Instruction(CilOperation.CallVirtual), Branch(CilOperation.BranchIfTrue, 3), Load(1), Return()] },
        { "an instance method", [Call(Method("Switch", isStatic: false)), Branch(CilOperation.BranchIfTrue, 3), Load(1), Return()] },
        { "a parameter", [Call(Method("Switch", parameters: [Bool])), Branch(CilOperation.BranchIfTrue, 3), Load(1), Return()] },
        { "an integer result", [Call(Method("Switch", result: CliTypeIdentity.Primitive("i4", CliValueKind.I4))),
            Branch(CilOperation.BranchIfTrue, 3), Load(1), Return()] },
        { "a call that ends the body", [Load(1), Call()] },
        { "a call before nops that end the body", [Call(), Nop()] },
        { "no branch after the call", [Call(), Instruction(CilOperation.Pop), Return()] },
        { "a branch with no target", [Call(), Instruction(CilOperation.BranchIfTrue), Return()] },
        { "a target outside the body", [Call(), Branch(CilOperation.BranchIfTrue, 99), Return()] },
        { "a backward branch", [Nop(), Call(), Branch(CilOperation.BranchIfTrue, 0), Return()] },
    };

    // Each shape's call is the one at the first call instruction.
    [Theory]
    [MemberData(nameof(Undecided))]
    public void AnythingElseDecidesNothing(string shape, CilInstruction[] instructions)
    {
        var body = Body(instructions);
        var call = Array.FindIndex(instructions, static instruction => instruction.Operation is CilOperation.Call or CilOperation.CallVirtual);

        Assert.True(Finder(true).Find(body.Instructions, Indices(body), call) is null, shape);
    }

    [Fact]
    public void AnInstructionThatIsNotACallDecidesNothing()
    {
        var body = Body(Load(1), Branch(CilOperation.BranchIfTrue, 0), Return());

        Assert.Null(Finder(true).Find(body.Instructions, Indices(body), 0));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new DecidedBranchFinder(null!, new Values(true)));
        Assert.Throws<ArgumentNullException>(() => new DecidedBranchFinder(new Calls(), null!));
    }

    private static DecidedBranchFinder Finder(bool value) => new(new Calls(), new Values(value));
}
