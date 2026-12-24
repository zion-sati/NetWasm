// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReachableMethods;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ReachableMethods.ReachableFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ReachableMethods;

// A method "Run" of the fixture assembly and bodies of it whose instruction offsets are their positions.
internal static class ReachableFixtures
{
    public static readonly AssemblyIdentity Assembly = new("reachable-fixture");

    public static readonly MethodDefinitionModel Definition = new(
        new EntityKey(Assembly, 2), new EntityKey(Assembly, 1), "Run", true, MethodSignatureModel.Create(CliValueKind.Void), 1);

    public static readonly MethodInstanceModel Method =
        new(Definition, CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, false), [], Definition.Signature);

    public static CilInstruction At(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    // The instructions at offsets 0, 1 and on, the last of them a return.
    public static CilMethodBody Straight(int count) => Body([.. Enumerable.Range(0, count - 1).Select(offset => At(offset, CilOperation.Nop)),
        At(count - 1, CilOperation.Return)]);

    public static CilMethodBody Body(params CilInstruction[] instructions) => Body(instructions, []);

    public static CilMethodBody Body(CilInstruction[] instructions, CilExceptionRegion[] regions) =>
        new(Definition, 1, [], [.. instructions]) { MethodInstance = Method, ExceptionRegions = [.. regions] };

    // A method named as given, which a call instruction can name.
    public static MethodInstanceModel Callee(string name)
    {
        var definition = new MethodDefinitionModel(
            new EntityKey(Assembly, 3), new EntityKey(Assembly, 1), name, true, MethodSignatureModel.Create(CliValueKind.Void), 1);
        return new(definition, CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, false), [], definition.Signature);
    }

    public static CliTypeIdentity Type(string name) => CliTypeIdentity.Named(Assembly, "Fixture", name, false);

    // The body's flow graph with empty stacks at the given instruction offsets; at every offset when none are given.
    public static ManagedMethodBody Managed(CilMethodBody body, params int[] stackOffsets)
    {
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var offsets = stackOffsets.Length > 0 ? stackOffsets : [.. graph.Blocks.SelectMany(block => block.Instructions).Select(instruction => instruction.Offset)];
        return new(Method, new ValidatedControlFlowGraph(
            graph,
            graph.Blocks.ToImmutableDictionary(block => block.Index, _ => ImmutableArray<CliValueKind>.Empty),
            offsets.ToImmutableDictionary(offset => offset, _ => ImmutableArray<CliValueKind>.Empty)));
    }

    public static ReachabilityInstructionAnalysis Facts(
        CliTypeIdentity[]? constructed = null, CliTypeIdentity[]? allocated = null, ReachabilityInstructionAnalysis[]? guarded = null) =>
        new([], [.. constructed ?? []], [.. allocated ?? []], [], [], [], [], [], [], [], []) { Guarded = [.. guarded ?? []] };

    public static TypeComparisonSite Site(CliTypeIdentity type) => new(type, [], []);

    public sealed class UnusedTypeRepository : ITypeRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new InvalidOperationException();
    }

    public sealed class UnusedFieldRepository : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => throw new InvalidOperationException();
    }

    public sealed class UnusedMethodRepository : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => throw new InvalidOperationException();
    }
}
