// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.GarbageCollection.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection.Tests.ByRefEffects;

// Methods whose arguments are addresses, and what the by-ref actors ask of the program.
internal static class ByRefFixtures
{
    private static readonly AssemblyIdentity Assembly = new("ByRefActors");
    internal static readonly EntityKey OwnerKey = new(Assembly, 0x02000001);
    internal static readonly EntityKey PairKey = new(Assembly, 0x02000002);
    internal static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Tests", "Owner", false);
    internal static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Tests", "Pair", true);
    internal static readonly CliTypeIdentity PairAddress = CliTypeIdentity.ManagedByReference(Pair);
    internal static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    internal static readonly CliTypeIdentity Int = CliTypeIdentity.FromStackKind(CliValueKind.I4);

    internal static MethodDefinitionModel Method(int number, CliTypeIdentity result, params CliTypeIdentity[] parameters) =>
        new(new(Assembly, 0x06000000 + number), OwnerKey, $"Method{number}", true, new(result, [.. parameters]), 1);

    internal static MethodInstanceModel Instance(MethodDefinitionModel method) =>
        new(method, method.DeclaringType == PairKey ? Pair : Owner, [], method.Signature);

    internal static CilInstruction I(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    internal static CilOperand Index(int index) => new CilOperand.Index(index);

    internal static CilOperand Entity(MethodDefinitionModel method) => new CilOperand.Entity(method.Key);

    internal static CilOperand Target(int offset) => new CilOperand.BranchTarget(offset);

    internal static ManagedMethodBody Body(Methods methods, MethodDefinitionModel definition, params CilInstruction[] instructions) =>
        Body(methods, definition, [], [], instructions);

    internal static ManagedMethodBody Body(Methods methods, MethodDefinitionModel definition, ImmutableArray<CliTypeIdentity> locals,
        ImmutableArray<CilExceptionRegion> regions, params CilInstruction[] instructions)
    {
        var instance = Instance(definition);
        var body = new CilMethodBody(definition, 8, [.. locals.Select(type => type.StackKind)], [.. instructions])
        {
            MethodInstance = instance,
            LocalSignatureTypes = locals,
            ExceptionRegions = regions,
        };
        var graph = ((IControlFlowGraphBuilderFactory)new ControlFlowGraphBuilderFactory()).Create().Build(body);
        return new(instance, new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(methods, methods, methods).Validate(graph));
    }

    // A method that only returns.
    internal static ManagedMethodBody Empty(params CliTypeIdentity[] parameters) =>
        Body(new Methods(), Method(1, Void, parameters), I(0, CilOperation.Return));

    internal static ByRefBodyRequest Request(ManagedMethodBody method, params int[] candidates) =>
        new("Self", method, [.. candidates], Lookups.Of(new Dictionary<string, ManagedByRefMethodEffects>()),
            new HashSet<string>(), new Dictionary<EntityKey, string>(), new Dictionary<string, DispatchCallSiteModel>());

    internal static ManagedByRefMethodEffects Effects(int[] written, int[] escaped, int[] returned) =>
        new([.. written], [.. escaped], [.. returned]);

    internal static void AssertEffects(ManagedByRefMethodEffects effects, int[] written, int[] escaped, int[] returned)
    {
        Assert.Equal(written, effects.WrittenArguments.Order());
        Assert.Equal(escaped, effects.EscapedArguments.Order());
        Assert.Equal(returned, effects.ReturnedArgumentAliases.Order());
    }
}
