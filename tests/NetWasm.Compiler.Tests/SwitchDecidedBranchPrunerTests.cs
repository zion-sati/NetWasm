// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests;

// A body is read past the branches its feature switches decide: a static, parameterless Boolean call the switches
// answer, then a forward branch on it, drops the code the answer skips. Anything else is read as written.
public sealed class SwitchDecidedBranchPrunerTests
{
    private static readonly AssemblyIdentity CoreLib = new("NetWasm.CoreLib");
    private static readonly CliTypeIdentity Bool = CliTypeIdentity.Primitive("bool", CliValueKind.I4);

    // Offsets are indices. The call at 0 answers the switch; the branch at 2, past a nop, jumps to 5.
    [Theory]
    [InlineData(true, CilOperation.BranchIfTrue, new[] { 5, 6 })]
    [InlineData(false, CilOperation.BranchIfFalse, new[] { 5, 6 })]
    [InlineData(false, CilOperation.BranchIfTrue, new[] { 3, 4, 5, 6 })]
    [InlineData(true, CilOperation.BranchIfFalse, new[] { 3, 4, 5, 6 })]
    public void ADecidedBranchKeepsOnlyTheCodeItReaches(bool value, CilOperation branch, int[] kept)
    {
        var body = Body(Call(), Nop(), Branch(branch, 5), Load(1), Return(), Load(2), Return());

        var pruned = Pruner(value).Prune(body);

        Assert.Equal(kept, pruned.Instructions.Select(static instruction => instruction.Offset));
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
        // The call at 2 would drop 2 to 5, but the branch at 1 lands at 4.
        { "a landing from before", [Load(1), Branch(CilOperation.BranchIfFalse, 4), Call(), Branch(CilOperation.BranchIfTrue, 6),
            Load(2), Return(), Load(3), Return()] },
        // The call at 0 would drop 0 to 3, but the branch at 5 lands at 1.
        { "a landing from after", [Call(), Nop(), Branch(CilOperation.BranchIfTrue, 4), Return(), Load(1), Branch(CilOperation.Branch, 1)] },
    };

    [Theory]
    [MemberData(nameof(Undecided))]
    public void AnythingElseIsReadAsWritten(string shape, CilInstruction[] instructions)
    {
        var body = Body(instructions);

        Assert.True(ReferenceEquals(body, Pruner(true).Prune(body)), shape);
    }

    // A branch inside the dropped range that lands inside it goes with it.
    [Fact]
    public void ALandingFromInsideTheRangeGoesWithIt()
    {
        var body = Body(Call(), Branch(CilOperation.BranchIfTrue, 5), Load(1), Branch(CilOperation.BranchIfFalse, 4), Nop(),
            Load(2), Return());

        Assert.Equal([5, 6], Pruner(true).Prune(body).Instructions.Select(static instruction => instruction.Offset));
    }

    [Fact]
    public void ABodyWithExceptionRegionsIsReadAsWritten()
    {
        var body = Body(Call(), Branch(CilOperation.BranchIfTrue, 3), Load(1), Load(2), Return()) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 4, 4, 1, null, null)],
        };

        Assert.Same(body, Pruner(true).Prune(body));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new SwitchDecidedBranchPruner(null!, new Values(true)));
        Assert.Throws<ArgumentNullException>(() => new SwitchDecidedBranchPruner(new Calls(), null!));
        Assert.Throws<ArgumentNullException>(() => Pruner(true).Prune(null!));
    }

    private static SwitchDecidedBranchPruner Pruner(bool value) => new(new Calls(), new Values(value));

    private static MethodInstanceModel Method(
        string name, bool isStatic = true, ImmutableArray<CliTypeIdentity> parameters = default, CliTypeIdentity? result = null)
    {
        var signature = new MethodSignatureModel(result ?? Bool, parameters.IsDefault ? [] : parameters);
        var definition = new MethodDefinitionModel(new EntityKey(CoreLib, 0x06000001), new EntityKey(CoreLib, 0x02000001), name,
            isStatic, signature, 0);
        return new(definition, CliTypeIdentity.Named(CoreLib, "System", "Switches", false), [], signature);
    }

    private static CilMethodBody Body(params CilInstruction[] instructions)
    {
        var numbered = instructions.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 }).ToImmutableArray();
        var method = new MethodDefinitionModel(new EntityKey(CoreLib, 0x06000009), new EntityKey(CoreLib, 0x02000002), "Read",
            true, MethodSignatureModel.Create(CliValueKind.I4), 0);
        return new CilMethodBody(method, 2, [], numbered);
    }

    // A call to the method in its operand, which the resolver below reads: the switch unless another is given.
    private static CilInstruction Call(MethodInstanceModel? method = null) =>
        new(0, 1, CilOperation.Call, new CilOperand.MethodInstance(method ?? Method("Switch")));

    private static CilInstruction Branch(CilOperation operation, int target) =>
        new(0, 1, operation, new CilOperand.BranchTarget(target));

    private static CilInstruction Load(int value) => new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static CilInstruction Nop() => Instruction(CilOperation.Nop);

    private static CilInstruction Return() => Instruction(CilOperation.Return);

    private static CilInstruction Instruction(CilOperation operation) => new(0, 1, operation, new CilOperand.None());

    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance { Value: var method } ? method : null;
    }

    // The switch answers the given value; any other method is no switch.
    private sealed class Values(bool value) : IFeatureSwitchValueSelector
    {
        public bool? Select(MethodDefinitionModel method) => method.Name == "Switch" ? value : null;
    }
}
