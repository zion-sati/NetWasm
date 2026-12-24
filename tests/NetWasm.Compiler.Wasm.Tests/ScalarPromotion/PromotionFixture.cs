// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;

namespace NetWasm.Compiler.Wasm.Tests.ScalarPromotion;

internal readonly record struct InstructionStep(
    CilInstruction Instruction,
    ImmutableArray<CliValueKind> EntryStack);

internal sealed class PromotionFixture
{
    public static InstructionStep Step(
        CilInstruction instruction,
        params CliValueKind[] entryStack) => new(instruction, [.. entryStack]);

    private readonly MethodDefinitionModel _body;
    private int _nextMethodToken = 2;

    public PromotionFixture()
    {
        Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        ByRefInt32 = CliTypeIdentity.ManagedByReference(Int32);
        _body = Definition(1, "Body", true, MethodSignatureModel.Create(CliValueKind.Void));
        Caller = new ManagedMethodIdentity("Tests.Body");
    }

    public CliTypeIdentity Int32 { get; }
    public CliTypeIdentity ByRefInt32 { get; }
    public ManagedMethodIdentity Caller { get; }

    public MethodInstanceModel Target(
        CliValueKind returnType,
        params CliTypeIdentity[] parameterTypes)
        => Target(returnType, true, parameterTypes);

    public MethodInstanceModel InstanceTarget(
        CliValueKind returnType,
        params CliTypeIdentity[] parameterTypes)
        => Target(returnType, false, parameterTypes);

    private MethodInstanceModel Target(
        CliValueKind returnType,
        bool isStatic,
        params CliTypeIdentity[] parameterTypes)
    {
        var signature = new MethodSignatureModel(
            CliTypeIdentity.FromStackKind(returnType),
            [.. parameterTypes]);
        var definition = Definition(
            _nextMethodToken++,
            "Target",
            isStatic,
            signature);
        return new(definition, Container, [], signature);
    }

    public static CilInstruction LocalAddress(int offset, int local) =>
        Instruction(offset, CilOperation.LoadLocalAddress, new CilOperand.Index(local));

    public static CilInstruction Call(int offset, MethodInstanceModel target) =>
        Instruction(offset, CilOperation.Call, new CilOperand.MethodInstance(target));

    public static CilInstruction Instruction(
        int offset,
        CilOperation operation,
        CilOperand? operand = null) => new(
            offset,
            offset + 1,
            operation,
            operand ?? new CilOperand.None());

    public StructuredMethod Method(
        ImmutableArray<CliTypeIdentity> locals,
        params InstructionStep[] steps)
    {
        var instructions = steps.Select(step => step.Instruction).ToImmutableArray();
        var blockId = new StructuredBlockId(0);
        var block = new StructuredBlockDefinition(
            blockId,
            instructions[0].Offset,
            instructions,
            steps[0].EntryStack,
            new StructuredFallthroughExit(null))
        {
            EndOffset = instructions[^1].NextOffset,
        };
        return new(
            new StructuredMethodHeader(
                _body,
                null,
                8,
                [.. locals.Select(type => type.StackKind)],
                locals,
                instructions),
            blockId,
            ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty
                .Add(blockId, block),
            new StructuredSequence([
                new StructuredCode(new(blockId, StructuredBlockRole.Owner)),
            ]),
            [],
            ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty,
            steps.ToImmutableDictionary(
                step => step.Instruction.Offset,
                step => step.EntryStack));
    }

    public StructuredMethod EntryStackResetMethod() => Method(
        [Int32],
        Step(LocalAddress(0, 0)),
        Step(Instruction(1, CilOperation.Nop),
            CliValueKind.ManagedAddress, CliValueKind.I4));

    public StructuredMethod InvalidConsumptionMethod() => Method(
        [Int32],
        Step(LocalAddress(0, 0)),
        Step(Instruction(1, CilOperation.Pop), CliValueKind.ManagedAddress),
        Step(Instruction(2, CilOperation.Nop),
            CliValueKind.ManagedAddress, CliValueKind.I4));

    public StructuredMethod RepeatedBlockCallMethod(MethodInstanceModel target)
    {
        var method = Method(
            [Int32],
            Step(LocalAddress(0, 0)),
            Step(Call(1, target), CliValueKind.ManagedAddress));
        var original = method.Blocks[method.EntryBlock];
        var duplicateId = new StructuredBlockId(1);
        var duplicate = original with { Id = duplicateId, StartOffset = 1 };
        return method with { Blocks = method.Blocks.Add(duplicateId, duplicate) };
    }

    public AddressTakenScalarPromotionPlan Plan(
        StructuredMethod method,
        MethodInstanceModel target,
        ManagedByRefMethodEffects effects,
        bool enabled = true) => AddressTakenScalarPromotionPlannerFactory.Create().Plan(
            Request(method, target, effects, enabled));

    public AddressTakenPromotionRequest Request(
        StructuredMethod method,
        MethodInstanceModel target,
        ManagedByRefMethodEffects effects,
        bool enabled = true)
    {
        var targetIdentity = new ManagedMethodIdentity(target.CanonicalName);
        var calls = method.Header.Instructions
            .Where(instruction => instruction.Operation == CilOperation.Call)
            .Select(instruction =>
            {
                var key = new ManagedCallSiteKey(Caller, instruction.Offset);
                return new ManagedCallSite(
                    key,
                    ManagedCallOperation.Direct,
                    targetIdentity,
                    target,
                    null);
            })
            .ToImmutableDictionary(call => call.Key);
        return new(
            method,
            Caller,
            Lookups.Of(calls),
            Lookups.Of(ImmutableDictionary<string, ManagedByRefMethodEffects>.Empty
                .Add(targetIdentity.CanonicalName, effects)),
            enabled);
    }

    private static MethodDefinitionModel Definition(
        int token,
        string name,
        bool isStatic,
        MethodSignatureModel signature) => new(
            new EntityKey(Assembly, 0x06000000 + token),
            new EntityKey(Assembly, 0x02000001),
            name,
            isStatic,
            signature,
            1);

    private static readonly AssemblyIdentity Assembly = new("promotion-tests");
    private static readonly CliTypeIdentity Container = CliTypeIdentity.Named(
        Assembly,
        "Tests",
        "Container",
        false);
}
