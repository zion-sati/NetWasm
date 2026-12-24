// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.EntryInitialization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.EntryInitialization;

// Instructions and flows for the actors that move type initialization checks, where the static fields A, B and Plain
// belong to the types of the same name.
internal static class EntryInitializationFixture
{
    public static readonly AssemblyIdentity Assembly = new("fixture");
    public static readonly StaticFieldOwner A = Owner(1);
    public static readonly StaticFieldOwner B = Owner(2);
    public static readonly StaticFieldOwner Plain = Owner(3);

    public static CilInstruction Op(CilOperation operation, CilOperand? operand = null) =>
        new(0, 1, operation, operand ?? new CilOperand.None());

    public static CilInstruction Branch(CilOperation operation, int target) => Op(operation, new CilOperand.BranchTarget(target));

    public static CilInstruction Access(StaticFieldOwner owner, CilOperation operation = CilOperation.LoadStaticField) =>
        Op(operation, new CilOperand.Entity(owner.Type));

    // The instructions at offsets 0, 1, 2 ...
    public static ControlFlowGraph Graph(params CilInstruction[] code) => new ControlFlowGraphBuilderFactory().Create().Build(Body(code));

    public static CilMethodBody Body(params CilInstruction[] code) => new(
        new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000009), "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.I4), 1), 2, [CliValueKind.I4],
        [.. code.Select((instruction, offset) => instruction with { Offset = offset, NextOffset = offset + 1 })]);

    public static EntryInitializationState State(params StaticFieldOwner[] checkedOwners) => new(checkedOwners);

    private static StaticFieldOwner Owner(int row) => new(new(Assembly, 0x02000000 + row), null);

    // Reads a static field access's owner off its operand; A initializes on access, B precisely, Plain never.
    internal sealed class Program : IStaticFieldAccessClassifier, IStaticFieldOwnerReader, ITypeInitializationReader,
        IPendingInitializationDecider, IUnobservableInstructionClassifier
    {
        public Dictionary<StaticFieldOwner, TypeInitialization> Types { get; } = new()
        {
            [A] = TypeInitialization.OnAccess,
            [B] = TypeInitialization.Precise,
            [Plain] = TypeInitialization.None,
        };

        public int Reads { get; private set; }

        bool IStaticFieldAccessClassifier.Classify(CilInstruction instruction) => instruction.Operand is CilOperand.Entity;

        StaticFieldOwner IStaticFieldOwnerReader.Read(CilInstruction access) =>
            Types.Keys.Single(owner => owner.Type == ((CilOperand.Entity)access.Operand).Key);

        TypeInitialization ITypeInitializationReader.Read(EntityKey type)
        {
            Reads++;
            return Types.Single(entry => entry.Key.Type == type).Value;
        }

        public bool IsPending(StaticFieldOwner owner, EntryInitializationState state) =>
            Types[owner] != TypeInitialization.None && !state.Checked.Contains(owner.InitializationKey);

        // Everything but a call.
        bool IUnobservableInstructionClassifier.Classify(CilInstruction instruction) => instruction.Operation != CilOperation.Call;
    }
}
