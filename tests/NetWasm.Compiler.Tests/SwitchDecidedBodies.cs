// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests;

// Bodies with a switch the feature switches decide: offsets are indices, and a call answers the switch unless another
// method is given.
internal static class SwitchDecidedBodies
{
    private static readonly AssemblyIdentity CoreLib = new("NetWasm.CoreLib");
    internal static readonly CliTypeIdentity Bool = CliTypeIdentity.Primitive("bool", CliValueKind.I4);

    internal static MethodInstanceModel Method(
        string name, bool isStatic = true, ImmutableArray<CliTypeIdentity> parameters = default, CliTypeIdentity? result = null)
    {
        var signature = new MethodSignatureModel(result ?? Bool, parameters.IsDefault ? [] : parameters);
        var definition = new MethodDefinitionModel(new EntityKey(CoreLib, 0x06000001), new EntityKey(CoreLib, 0x02000001), name,
            isStatic, signature, 0);
        return new(definition, CliTypeIdentity.Named(CoreLib, "System", "Switches", false), [], signature);
    }

    internal static CilMethodBody Body(params CilInstruction[] instructions)
    {
        var numbered = instructions.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 }).ToImmutableArray();
        var method = new MethodDefinitionModel(new EntityKey(CoreLib, 0x06000009), new EntityKey(CoreLib, 0x02000002), "Read",
            true, MethodSignatureModel.Create(CliValueKind.I4), 0);
        return new CilMethodBody(method, 2, [], numbered);
    }

    // A call to the method in its operand, which the resolver below reads: the switch unless another is given.
    internal static CilInstruction Call(MethodInstanceModel? method = null) =>
        new(0, 1, CilOperation.Call, new CilOperand.MethodInstance(method ?? Method("Switch")));

    internal static CilInstruction Branch(CilOperation operation, int target) =>
        new(0, 1, operation, new CilOperand.BranchTarget(target));

    internal static CilInstruction Load(int value) => new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    internal static CilInstruction Nop() => Instruction(CilOperation.Nop);

    internal static CilInstruction Return() => Instruction(CilOperation.Return);

    internal static CilInstruction Instruction(CilOperation operation) => new(0, 1, operation, new CilOperand.None());

    internal sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance { Value: var method } ? method : null;
    }

    // The switch answers the given value; any other method is no switch.
    internal sealed class Values(bool value) : IFeatureSwitchValueSelector
    {
        public bool? Select(MethodDefinitionModel method) => method.Name == "Switch" ? value : null;
    }

    internal static ImmutableDictionary<int, int> Indices(CilMethodBody body) =>
        body.Instructions.Select(static (instruction, index) => (instruction.Offset, index))
            .ToImmutableDictionary(static pair => pair.Offset, static pair => pair.index);
}
