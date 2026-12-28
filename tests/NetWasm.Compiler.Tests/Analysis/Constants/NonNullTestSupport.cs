// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using Code = (CilOperation Operation, CilOperand? Operand);

// Validated bodies for the analyses of references that are not null: methods of the fixture's type, the instructions
// they are written in, and a resolver that names each call's method.
internal static class NonNullTestSupport
{
    internal static readonly AssemblyIdentity Assembly = new("NonNullFixture");
    internal static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Fixture", "Factories", false);
    internal static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Fixture", "Pair", true);
    internal static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
    internal static readonly CliTypeIdentity Int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    internal static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);

    internal static readonly CilOperand Field = new CilOperand.FieldInstance(new(
        new FieldDefinitionModel(new(Assembly, 0x04000001), new(Assembly, 0x02000001), "cached", CliValueKind.ManagedReference, true),
        Owner, Object));

    internal static string Site(MethodInstanceModel caller, int offset) => $"{caller.CanonicalName}@{offset:x8}";

    internal static MethodInstanceModel Method(int token, CliTypeIdentity? returns = null, CliTypeIdentity[]? parameters = null,
        bool isStatic = true, bool isVirtual = false, CliTypeIdentity? owner = null, int rva = 1, string? name = null)
    {
        var signature = new MethodSignatureModel(returns ?? Object, [.. parameters ?? []]);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000001), name ?? $"M{token}",
            isStatic, signature, rva)
        { IsVirtual = isVirtual };
        return new(definition, owner ?? Owner, [], signature);
    }

    internal static ManagedMethodBody Body(MethodInstanceModel method, Code[] code, CliTypeIdentity[]? locals = null,
        CilExceptionRegion[]? regions = null, int[]? nonNullArguments = null)
    {
        var body = new CilMethodBody(method.Definition, 8, [.. (locals ?? []).Select(static local => local.StackKind)],
            [.. code.Select(static (instruction, index) =>
                new CilInstruction(index, index + 1, instruction.Operation, instruction.Operand ?? new CilOperand.None()))])
        {
            LocalSignatureTypes = [.. locals ?? []],
            ExceptionRegions = [.. regions ?? []],
            MethodInstance = method,
            NonNullArguments = [.. nonNullArguments ?? []],
        };
        var validated = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(new Repository(), new Repository(), new Repository())
            .Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));
        return new ManagedMethodBody(method, validated);
    }

    internal static Code New(CliTypeIdentity type, CliTypeIdentity[]? parameters = null)
    {
        var signature = new MethodSignatureModel(Void, [.. parameters ?? []]);
        var constructor = new MethodDefinitionModel(new(Assembly, 0x06000fff), new(Assembly, 0x02000001), ".ctor", false, signature, 1);
        return (CilOperation.NewObject, new CilOperand.MethodInstance(new(constructor, type, [], signature)));
    }

    // The creation of an object whose constructor's code follows.
    internal static Code Create(CliTypeIdentity type) =>
        (CilOperation.NewObject, new CilOperand.MethodInstance(((CilOperand.MethodInstance)New(type).Operand!).Value with { CreatesOnly = true }));

    internal static Code Call(MethodInstanceModel method) => (CilOperation.Call, new CilOperand.MethodInstance(method));

    internal static Code Arg(int index) => (CilOperation.LoadArgument, new CilOperand.Index(index));

    internal static Code Int(int value) => (CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    internal static Code Load() => (CilOperation.LoadStaticField, Field);

    internal static Code Branch(CilOperation operation, int target) => (operation, new CilOperand.BranchTarget(target));

    internal static Code Dup() => (CilOperation.Duplicate, null);

    internal static Code Pop() => (CilOperation.Pop, null);

    internal static Code Ret() => (CilOperation.Return, null);

    // Resolves a call to the method in its operand, unless the method is named Unresolved.
    internal sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance { Value: var method } && method.Definition.Name != "Unresolved" ? method : null;
    }

    internal sealed class Intrinsics(HashSet<EntityKey> keys) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return keys.Contains(method);
        }
    }

    internal sealed class Repository : ITypeRepository, IFieldRepository, IMethodRepository
    {
        // Every fixture type is a class, which an instance method's this and a constructor's type ask for.
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(key, "Fixture", key.ToString(), false, [], []);

        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }

    internal static INonNullValueFlow Flow() => NonNullValueFlowFactory.Create(new Calls(), new StackEffectResolver(new Calls()));

    internal static Code StoreLocal(int index) => (CilOperation.StoreLocal, new CilOperand.Index(index));

    internal static Code LoadLocal(int index) => (CilOperation.LoadLocal, new CilOperand.Index(index));

    internal static Code Null() => (CilOperation.LoadNull, null);
}
