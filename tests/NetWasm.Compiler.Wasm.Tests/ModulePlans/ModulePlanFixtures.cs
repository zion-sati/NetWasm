// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests.ModulePlans;

// Emissions and requests of methods given by their instructions alone.
internal static class ModulePlanFixtures
{
    public static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Test", "Owner", isValueType: false);
    public static readonly CliTypeIdentity Generic = CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(Assembly, "Test", "Generic`1", isValueType: false), [CliTypeIdentity.Primitive("i4", CliValueKind.I4)]);

    public static WasmEmissionRequest Request() => CreateEmissionRequest() with
    {
        Methods = ImmutableDictionary<EntityKey, StructuredMethod>.Empty,
        MethodInstances = ImmutableDictionary<string, MethodInstanceModel>.Empty,
    };

    public static MethodDefinitionModel Definition(int token, string name = "Run") =>
        new FakeProgram().GetMethod(EntryKey) with { Key = Key(token), Name = name };

    public static MethodInstanceModel Instance(int token, CliTypeIdentity? type = null, string name = "Run")
    {
        var definition = Definition(token, name);
        return new(definition, type ?? Owner, [], definition.Signature);
    }

    public static StructuredMethod Body(MethodDefinitionModel method, MethodInstanceModel? instance, params CilInstruction[] instructions) =>
        new(new StructuredMethodHeader(method, instance, 8, [], [], [.. instructions]),
            new StructuredBlockId(0),
            ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty,
            StructuredSequence.Empty,
            [],
            ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty);

    public static StructuredMethodEmission MethodEmission(string identity, int token, params CilInstruction[] instructions) =>
        new(new ManagedMethodIdentity(identity), Body(Definition(token), null, instructions));

    public static ManagedDefinitionOrder Definitions(int[] methods, params string[] constructed) => new(
        [.. methods.Select(static token => new ManagedDefinitionEmission(new ManagedMethodIdentity($"method {token:x8}"), Key(token)))],
        [.. constructed.Select(static name => new ManagedMethodIdentity(name))]);
}
