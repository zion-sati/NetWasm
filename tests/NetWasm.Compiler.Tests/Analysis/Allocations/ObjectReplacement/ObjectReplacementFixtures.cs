// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

// A class of two fields, its constructors, and bodies that use its objects.
internal static class ObjectReplacementFixtures
{
    internal static readonly AssemblyIdentity Assembly = new("fixture");
    internal static readonly EntityKey PairKey = new(Assembly, 0x02000001);
    internal static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    internal static readonly CliTypeIdentity Int64 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    internal static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Fixture", "Pair", isValueType: false);
    internal static readonly CliTypeIdentity Other = CliTypeIdentity.Named(Assembly, "Fixture", "Other", isValueType: false);
    internal static readonly EntityKey PointKey = new(Assembly, 0x02000002);
    internal static readonly CliTypeIdentity Point = CliTypeIdentity.Named(Assembly, "Fixture", "Point", isValueType: true);
    internal static readonly FieldInstanceModel First = Field(1, "First", Int32);
    internal static readonly FieldInstanceModel Second = Field(2, "Second", Int64);
    internal static readonly EntityKey FirstKey = First.Definition.Key;
    internal static readonly EntityKey SecondKey = Second.Definition.Key;

    internal static FieldInstanceModel Field(int token, string name, CliTypeIdentity type) =>
        new(new FieldDefinitionModel(new(Assembly, 0x04000000 + token), PairKey, name, type.StackKind, false) { SignatureType = type },
            Pair, type);

    internal static MethodInstanceModel Constructor(int token, params CliTypeIdentity[] parameters) =>
        Method(token, ".ctor", isStatic: false, Pair, parameters);

    internal static MethodInstanceModel Method(
        int token, string name, bool isStatic, CliTypeIdentity declaringType, params CliTypeIdentity[] parameters)
    {
        var signature = MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void), parameters);
        return new(new(new(Assembly, 0x06000000 + token), PairKey, name, isStatic, signature, 1), declaringType, [], signature);
    }

    internal static CilMethodBody Body(CilBuilder code, params CilExceptionRegion[] regions)
    {
        var method = Method(0x100, "Run", isStatic: true, Pair);
        return new(method.Definition, 8, [CliValueKind.ManagedReference, CliValueKind.ManagedReference, CliValueKind.ManagedReference],
            code.Build())
        {
            LocalSignatureTypes = [Pair, Pair, Pair],
            ExceptionRegions = [.. regions],
        };
    }

    // The facts of a body, with what is on the stack at the instructions given and nothing at the others.
    internal static ObjectReplacementMethod Facts(CilMethodBody body, params (int Offset, CliValueKind[] Stack)[] stacks)
    {
        var entryStacks = body.Instructions.ToDictionary(static instruction => instruction.Offset, static _ => ImmutableArray<CliValueKind>.Empty);
        foreach (var (offset, stack) in stacks) entryStacks[offset] = [.. stack];
        return new ObjectReplacementMethodReader(new ControlFlowGraphBuilderFactory().Create(), new KnownStacks(entryStacks),
            new HandlerInstructionFinder()).Read(body, new NonFallthroughEntryFinder().Find(body));
    }

    internal static ReplaceableAllocation Allocation(int index, int local, params ConstructorFieldStore[] stores) =>
        new(index, local, Pair, Constructor(1), [.. stores]);
}

// Finds the stacks given.
internal sealed class KnownStacks(Dictionary<int, ImmutableArray<CliValueKind>> stacks) : ITypedStackValidator
{
    public ValidatedControlFlowGraph Validate(ControlFlowGraph graph) => new(graph, StackDictionary.From(stacks), StackDictionary.From(stacks));
}

// Bodies' instructions around objects.
internal static class ObjectReplacementCil
{
    extension(CilBuilder code)
    {
        // local = new Pair(), at the instruction it starts at.
        internal CilBuilder New(int local) => code.New(local, Constructor(1));

        internal CilBuilder New(int local, MethodInstanceModel constructor) => code
            .Op(CilOperation.NewObject, new CilOperand.MethodInstance(constructor)).Local(CilOperation.StoreLocal, local);

        internal CilBuilder Load(int local) => code.Local(CilOperation.LoadLocal, local);

        internal CilBuilder Copy(int from, int to) => code.Load(from).Local(CilOperation.StoreLocal, to);

        internal CilBuilder Access(CilOperation operation, FieldInstanceModel field) =>
            code.Op(operation, new CilOperand.FieldInstance(field));
    }
}

// Names an access's field by its instantiation alone.
internal sealed class InstanceFieldReader : IAccessedFieldReader
{
    public AccessedField Read(CilInstruction instruction)
    {
        var field = ((CilOperand.FieldInstance)instruction.Operand).Value;
        return new(field.Definition.Key, field.FieldType, field.Definition.DeclaringType);
    }
}

// Every type but the ones refused.
internal sealed class FakeFieldClassifier(params CliTypeIdentity[] refused) : IReplaceableFieldClassifier
{
    public bool Classify(AccessedField field) => !refused.Contains(field.Type);
}

// The definitions given, by key, and otherwise a plain struct's.
internal sealed class FakeTypes(params TypeDefinitionModel[] definitions) : ITypeRepository, ITypeDefinitionResolver
{
    public TypeDefinitionModel GetTypeDefinition(EntityKey key) =>
        definitions.FirstOrDefault(definition => definition.Key == key) ?? new(key, "Fixture", "Plain", true, [], []);

    public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
        definitions.FirstOrDefault(definition => (identity.ElementType ?? identity).CanonicalName.EndsWith(definition.Name, StringComparison.Ordinal)) ??
            new(PointKey, "Fixture", "Plain", true, [], []);
}

// The method an instruction names, unless it is left unresolved.
internal sealed class OperandMethodResolver : ICalledMethodResolver
{
    public MethodInstanceModel? Resolve(CilInstruction instruction) => (instruction.Operand as CilOperand.MethodInstance)?.Value;
}
