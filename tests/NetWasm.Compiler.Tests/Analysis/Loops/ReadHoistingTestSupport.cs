// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

using Code = (CilOperation Operation, CilOperand Operand);

// The read hoister's fixture, shared by its rule tests and its actors' own tests: `static void M(Holder h, int go,
// long wide, float real, Pair pair)` with one int local the body gives no type, the fields it reads, and the loop
// `br test; nop; body; test; pop; ldarg.1; brtrue 1; ret` with a test that leaves one value.
internal static class ReadHoistingTestSupport
{
    internal static readonly AssemblyIdentity Fixture = new("ReadHoisterRules");
    internal static readonly EntityKey HolderKey = new(Fixture, 0x02000001);
    internal static readonly CliTypeIdentity Holder = CliTypeIdentity.Named(Fixture, "Fixture", "Holder", false);
    internal static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Fixture, "Fixture", "Pair", true);
    internal static readonly CliTypeIdentity I4 = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    internal static readonly CliTypeIdentity I8 = CliTypeIdentity.FromStackKind(CliValueKind.I8);
    internal static readonly CliTypeIdentity F4 = CliTypeIdentity.FromStackKind(CliValueKind.F4);
    internal static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
    internal static readonly CliTypeIdentity OpenList =
        CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(Fixture, "Fixture", "List`1", false), [CliTypeIdentity.GenericParameter(false, 0)]);

    internal static readonly Code ReadCount = Field(CilOperation.LoadField, 1, "count", I4);
    internal static readonly Code ReadWide = Field(CilOperation.LoadField, 2, "wide", I8);
    internal static readonly Code ReadReal = Field(CilOperation.LoadField, 3, "real", F4);
    internal static readonly Code ReadItem = Field(CilOperation.LoadField, 4, "item", Object);
    internal static readonly Code ReadOpen = Field(CilOperation.LoadField, 5, "open", OpenList);
    internal static readonly Code ReadShared = Field(CilOperation.LoadStaticField, 6, "shared", I4, isStatic: true);
    internal static readonly Code WriteShared = Field(CilOperation.StoreStaticField, 6, "shared", I4, isStatic: true);
    internal static readonly Code WriteBox = Field(CilOperation.StoreField, 7, "box", Pair);

    // The loop around the test and the body, and the loop as the Roslyn loop finder gives it.
    internal static (CilMethodBody Body, RoslynLoop Loop) Loop(Code[] test, Code[]? body = null, CliTypeIdentity? returns = null,
        CliTypeIdentity[]? locals = null, CilExceptionRegion[]? regions = null)
    {
        body ??= [];
        var condition = 2 + body.Length;
        var end = condition + test.Length + 2;
        Code[] tail = returns is null ? [Op(CilOperation.Return)] : [Int(0), Op(CilOperation.Return)];
        return (Body([To(CilOperation.Branch, condition), Op(CilOperation.Nop), .. body, .. test, Op(CilOperation.Pop), Arg(1),
            To(CilOperation.BranchIfTrue, 1), .. tail], returns, locals, regions), new RoslynLoop(0, condition, end));
    }

    // M's body: the instructions at offsets 0, 1, ..., one int local unless locals are given, typed only then.
    internal static CilMethodBody Body(Code[] code, CliTypeIdentity? returns = null, CliTypeIdentity[]? locals = null,
        CilExceptionRegion[]? regions = null)
    {
        var signature = new MethodSignatureModel(returns ?? CliTypeIdentity.FromStackKind(CliValueKind.Void), [Holder, I4, I8, F4, Pair]);
        var method = new MethodDefinitionModel(new(Fixture, 0x06000001), HolderKey, "M", true, signature, 1);
        return new CilMethodBody(method, 8, locals is null ? [CliValueKind.I4] : [.. locals.Select(static local => local.StackKind)],
            [.. code.Select(static (instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Operation, instruction.Operand))])
        {
            LocalSignatureTypes = [.. locals ?? []],
            ExceptionRegions = [.. regions ?? []],
        };
    }

    // The method's facts with its real branch layout and handlers; the field effects and the skippable instructions
    // are the real ones unless given.
    internal static ReadHoistingMethod Method(CilMethodBody body, IFieldLoadEffects? effects = null,
        ISkippableLoopInstructionFinder? skippable = null) =>
        new(body, new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(body),
            effects ?? new FieldLoadEffectsFactory(new NoCalls(), new PureMathCallClassifier(), NoVersionMarks.Instance, new Facts(), new FieldStorageClassifier(), FieldStoreFixtures.Places(new Facts(), new Facts()), FixedStaticAccessInitializers.Running, new SlotDeclaredTypeReader(new ArgumentTypeReader()), new AddressTakenVariableFinder())
                .Create(body),
            new HandlerInstructionFinder().Find(body), new AddressTakenVariableFinder().Find(body.Instructions), skippable ?? new SkippableLoopInstructionFinder(new LoopExitFinder()), new SlotDeclaredTypeReader(new ArgumentTypeReader()));

    internal static Code Field(CilOperation operation, int token, string name, CliTypeIdentity type, bool isStatic = false) =>
        (operation, new CilOperand.FieldInstance(new(
            new FieldDefinitionModel(new(Fixture, 0x04000000 + token), HolderKey, name, type.StackKind, isStatic) { SignatureType = type },
            Holder, type)));

    internal static Code Arg(int index) => (CilOperation.LoadArgument, new CilOperand.Index(index));

    internal static Code Local(CilOperation operation, int index) => (operation, new CilOperand.Index(index));

    internal static Code Int(int value) => (CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    internal static Code Op(CilOperation operation) => (operation, new CilOperand.None());

    internal static Code To(CilOperation operation, int target) => (operation, new CilOperand.BranchTarget(target));

    internal static Code Test(CliTypeIdentity type) => (CilOperation.IsInstance, new CilOperand.TypeIdentity(type));

    internal sealed class NoCalls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }

    // Holder is a class; a field is looked up by key only when given.
    internal sealed class Facts(params FieldDefinitionModel[] known) : ITypeRepository, IFieldRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) =>
            key == HolderKey ? new(key, "Fixture", "Holder", false, [], []) : throw new KeyNotFoundException(key.ToString());

        public FieldDefinitionModel GetField(EntityKey key) =>
            known.FirstOrDefault(field => field.Key == key) ?? throw new KeyNotFoundException(key.ToString());
    }
}
