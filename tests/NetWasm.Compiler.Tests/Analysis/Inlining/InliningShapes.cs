// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Inlining;

// Small bodies, methods and calls the inlining actors' tests are given.
internal static class InliningShapes
{
    internal static readonly AssemblyIdentity Assembly = new("Inlinee");
    internal static readonly CliTypeIdentity Integer = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    internal static readonly CliTypeIdentity Point = CliTypeIdentity.Named(Assembly, "Fixture", "Point", isValueType: true);
    internal static readonly CliTypeIdentity Other = CliTypeIdentity.Named(Assembly, "Fixture", "Other", isValueType: true);

    internal static CilMethodBody Body(CliTypeIdentity[] locals, CilInstruction[] instructions) =>
        new(Method("Callee", 0, isStatic: true), 4, [.. locals.Select(static type => type.StackKind)], [.. instructions])
        {
            LocalSignatureTypes = [.. locals],
            InitializesLocals = true,
        };

    internal static MethodDefinitionModel Method(string name, int parameters, bool isStatic) => new(
        new(Assembly, 0x06000001 + parameters), new(Assembly, 0x02000001), name, isStatic,
        MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void), [.. Enumerable.Repeat(Integer, parameters)]), 1);

    internal static CilOperand.MethodInstance Constructor(CliTypeIdentity type, int parameters, bool isStatic = false)
    {
        var definition = Method(isStatic ? "Create" : ".ctor", parameters, isStatic);
        return new CilOperand.MethodInstance(new MethodInstanceModel(definition, type, [], definition.Signature));
    }

    internal static CilOperand.Index Local(int index) => new(index);

    internal static CilInstruction I(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    internal static MethodInstanceModel Instance(MethodDefinitionModel definition, CliTypeIdentity? type = null) =>
        new(definition, type ?? Point, [], definition.Signature);

    internal static MethodInstanceModel Instance(string name, bool isStatic, params CliTypeIdentity[] parameters)
    {
        var signature = MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void), [.. parameters]);
        return Instance(Method(name, 0, isStatic) with { Signature = signature });
    }

    internal static CilOperand.MethodInstance Of(MethodInstanceModel method) => new(method);

    internal static CilOperand.BranchTarget Target(int offset) => new(offset);

    // The body's producers, with the entry stack of each instruction in turn; null where it is unknown.
    internal static StackSlotProducers Producers(CilMethodBody body, params CliValueKind[]?[] stacks) => new(
        body,
        stacks.Select(static (stack, index) => (stack, index)).Where(static entry => entry.stack is not null)
            .ToDictionary(entry => body.Instructions[entry.index].Offset, static entry => ImmutableArray.Create(entry.stack!)));

    internal static ManagedInliningPlan Plan(MethodInstanceModel method, CilMethodBody body) => new(method, body) { ILBytes = 1 };

    internal static InliningCaller Caller(StackSlotProducers producers, params (bool IsArgument, int Index)[] exposed) =>
        new(Instance("Caller", true, Integer, Point), producers, exposed.ToHashSet(), new(ImmutableHashSet<int>.Empty));
}
