// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.DeadValues;

using Code = (CilOperation Operation, CilOperand? Operand);

// Static methods of one fixture type taking two ints, their validated bodies, and a program of them.
internal static class EffectFreeTestSupport
{
    internal static readonly AssemblyIdentity Assembly = new("EffectFreeFixture");
    internal static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Fixture", "Pure", false);
    internal static readonly CliTypeIdentity Int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    internal static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);

    internal static MethodInstanceModel Method(int token, Func<MethodDefinitionModel, MethodDefinitionModel>? shape = null,
        CliTypeIdentity[]? parameters = null, bool isStatic = true)
    {
        var signature = new MethodSignatureModel(Int32, [.. parameters ?? [Int32, Int32]]);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000001), $"M{token}",
            isStatic, signature, 1);
        return new(shape is null ? definition : shape(definition), Owner, [], signature);
    }

    internal static ManagedMethodBody Body(MethodInstanceModel method, Code[] code, CilExceptionRegion[]? regions = null,
        ImmutableHashSet<string>? effectFreeCallees = null, int[]? suspending = null)
    {
        var body = new CilMethodBody(method.Definition, 8, [],
            [.. code.Select((instruction, index) =>
                new CilInstruction(index, index + 1, instruction.Operation, instruction.Operand ?? new CilOperand.None())
                {
                    Suspends = suspending?.Contains(index) == true,
                })])
        {
            ExceptionRegions = [.. regions ?? []],
            MethodInstance = method,
            EffectFreeCallees = effectFreeCallees ?? [],
        };
        var validated = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(new Repository(), new Repository(), new Repository())
            .Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));
        return new ManagedMethodBody(method, validated);
    }

    internal static ReachableProgram Program(ManagedMethodBody[] methods, ManagedMethodBody[]? constructed = null) =>
        new(null, methods.ToImmutableDictionary(static body => body.Method.Definition.Key).ToProgramDictionary(), [], [], [], [], [], [],
            ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, [])
        {
            ConstructedMethods = (constructed ?? []).ToImmutableDictionary(static body => body.Method.CanonicalName).ToProgramDictionary(),
        };

    internal static Code Call(MethodInstanceModel method) => (CilOperation.Call, new CilOperand.MethodInstance(method));

    internal static Code Arg(int index) => (CilOperation.LoadArgument, new CilOperand.Index(index));

    internal static Code Int(int value) => (CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    internal static Code Op(CilOperation operation) => (operation, null);

    internal static Code Branch(CilOperation operation, int target) => (operation, new CilOperand.BranchTarget(target));

    internal sealed class Repository : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(key, "Fixture", key.ToString(), false, [], []);

        public FieldDefinitionModel GetField(EntityKey key) => new(key, new(Assembly, 0x02000001), "Value", CliValueKind.I4, true);

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
