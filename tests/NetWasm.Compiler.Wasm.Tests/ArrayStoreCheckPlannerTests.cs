// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Arrays;

namespace NetWasm.Compiler.Wasm.Tests;

// The planner asks the exact array store analysis about the structured body it emits, typing each argument as the
// header's signature does, and asks nothing when the checks are kept.
public sealed class ArrayStoreCheckPlannerTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Strings = CliTypeIdentity.SzArray(
        CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false));

    [Fact]
    public void RejectsMissingServicesAndMethod()
    {
        Assert.Throws<ArgumentNullException>(() => new ArrayStoreCheckPlanner(null!, new Stores()));
        Assert.Throws<ArgumentNullException>(() => new ArrayStoreCheckPlanner(new Arguments(), null!));
        Assert.Throws<ArgumentNullException>(() => new ArrayStoreCheckPlanner(new Arguments(), new Stores()).Plan(null!, true));
    }

    [Fact]
    public void AsksTheAnalysisAboutTheStructuredBodyOnlyWhenEnabled()
    {
        var stores = new Stores();
        var planner = new ArrayStoreCheckPlanner(new Arguments(), stores);
        var method = Method();

        Assert.Empty(planner.Plan(method, false));
        Assert.Null(stores.Instructions);

        Assert.Equal([7], planner.Plan(method, true));
        Assert.Equal(method.Header.Instructions, stores.Instructions);
        Assert.Same(method.InstructionEntryStacks, stores.EntryStacks);
        Assert.Equal(method.Header.LocalSignatureTypes, stores.Locals);
        Assert.Equal(Strings, stores.Argument!(0));
    }

    private static StructuredMethod Method()
    {
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Store", true,
            new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [Strings]), 1);
        ImmutableArray<CilInstruction> instructions = [new(0, 1, CilOperation.Return, new CilOperand.None())];
        return new StructuredMethod(
            new(definition, null, 0, [CliValueKind.ManagedReference], [Strings], instructions),
            new(0),
            ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty,
            new([]),
            [], ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty.Add(0, []));
    }

    private sealed class Arguments : IArgumentSignatureTypeResolver
    {
        public CliTypeIdentity Resolve(StructuredMethodHeader header, int index) =>
            header.Method.Signature.ParameterSignatureTypes[index];
    }

    // Records what the planner asks and answers with one store.
    private sealed class Stores : IExactArrayStoreAnalysis
    {
        public ImmutableArray<CilInstruction>? Instructions { get; private set; }
        public IReadOnlyDictionary<int, ImmutableArray<CliValueKind>>? EntryStacks { get; private set; }
        public ImmutableArray<CliTypeIdentity> Locals { get; private set; }
        public Func<int, CliTypeIdentity>? Argument { get; private set; }

        public ImmutableHashSet<int> ExactStores(
            ImmutableArray<CilInstruction> instructions,
            IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks,
            ImmutableArray<CliTypeIdentity> localSignatureTypes,
            Func<int, CliTypeIdentity> argumentType)
        {
            (Instructions, EntryStacks, Locals, Argument) = (instructions, instructionEntryStacks, localSignatureTypes, argumentType);
            return [7];
        }
    }
}
