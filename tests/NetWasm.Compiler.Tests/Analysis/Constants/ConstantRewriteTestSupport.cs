// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

internal static class ConstantRewriteTestSupport
{
    internal static readonly AssemblyIdentity Assembly = new("ConstantsFixture");
    internal static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Fixture", "Helpers", false);
    internal static readonly EntityKey TypeKey = new(Assembly, 0x02000001);

    internal static MethodInstanceModel Method(int token = 1) => new(
        new(new(Assembly, 0x06000000 + token), TypeKey, "UserPredicate", true,
            MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.ManagedReference), 1),
        Owner, [], MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.ManagedReference));

    internal static CilInstruction Instruction(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    internal static CilMethodBody Body(params CilInstruction[] instructions) => new(Method().Definition, 4, [CliValueKind.I4], [.. instructions]);

    internal static ConstantOperandReader Operands(MethodFacts facts) => new(facts, facts, facts, Constructors(facts));

    internal static PreciseStaticConstructorClassifier Constructors(MethodFacts facts) => new(facts);

    internal static EffectFreeLoadFinder Loads(MethodFacts facts) => new(facts, facts, Constructors(facts));

    internal static ConstantComparisonEvaluator Comparisons(MethodFacts facts) => new(facts);

    internal static ConstantCallEvaluator Evaluator(MethodFacts facts, IClosedTypeIdentityComparer? types = null) =>
        new(facts, facts, facts, Constructors(facts), facts, Operands(facts), Comparisons(facts), new NetWasm.Compiler.Analysis.MethodSpecializer([]), types ?? ClosedTypeIdentityComparerTests.Comparer());

    // System.Nullable<T> of the fixture, and the reader of which boxes give null, which knows its fields.
    internal static CliTypeIdentity Nullable(CliTypeIdentity type) =>
        CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(Assembly, "System", "Nullable`1", true), [type]);

    internal static readonly FieldDefinitionModel HasValue = new(new(Assembly, 0x04000002), TypeKey, "hasValue", CliValueKind.I4, false);

    internal static BoxPresenceReader Presences()
    {
        var facts = new MethodFacts();
        FieldDefinitionModel[] fields =
        [
            new(new(Assembly, 0x04000001), TypeKey, "value", CliValueKind.I4, false),
            new(new(Assembly, 0x04000003), TypeKey, "hasValue", CliValueKind.I4, true),
            HasValue,
        ];
        foreach (var field in fields) facts.Fields.Add(field.Key, field);
        facts.Definition = facts.Definition with { Fields = [.. fields.Select(static field => field.Key)] };
        return new(new NullableTypeResolver(), facts, facts);
    }

    internal static IConstantValueFlow Flow() => new ConstantValueFlow(new StackEffectResolver(OperandCalledMethodResolver.Instance), UnreadStaticArrayLengths.Instance);

    internal static IControlFlowGraphBuilder Graph(CilMethodBody body) => new FixedGraph(
        new ControlFlowGraphBuilderFactory().Create().Build(body));

    private sealed class FixedGraph(ControlFlowGraph graph) : IControlFlowGraphBuilder
    {
        public ControlFlowGraph Build(CilMethodBody body)
        {
            Assert.Same(graph.MethodBody, body);
            return graph;
        }
    }

    internal sealed class MethodFacts : IMethodBodyReader, ICalleeMethodBodyReader, ICalledMethodResolver, ITypeDefinitionResolver, IMethodRepository, IRuntimeIntrinsicRegistry,
        IFieldRepository, ITypeRepository
    {
        public bool TryReadMethodBody(
            MethodDefinitionModel method,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out CilMethodBody? body) =>
            new CalleeMethodBodyReader(this).TryReadMethodBody(method, out body);

        public bool TryReadMethodBody(
            MethodInstanceModel method,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out CilMethodBody? body) =>
            new CalleeMethodBodyReader(this).TryReadMethodBody(method, out body);

        internal Dictionary<EntityKey, CilMethodBody> Bodies { get; } = [];
        internal Dictionary<EntityKey, FieldDefinitionModel> Fields { get; } = [];
        internal bool HasInitializer { get; set; }
        internal bool IsIntrinsic { get; set; }
        internal TypeDefinitionModel Definition { get; set; } = new(TypeKey, "Fixture", "Helpers", false, [], []);

        public CilMethodBody ReadMethodBody(MethodDefinitionModel method) => Bodies[method.Key];
        public CilMethodBody ReadMethodBody(MethodInstanceModel method) => Bodies[method.Definition.Key];
        public MethodInstanceModel? Resolve(CilInstruction instruction) => (instruction.Operand as CilOperand.MethodInstance)?.Value;
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => HasInitializer
            ? Definition with { Methods = [new EntityKey(Assembly, 0x0600ffff)] }
            : Definition;
        public FieldDefinitionModel GetField(EntityKey key) => Fields[key];
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => ResolveTypeIdentity(Owner);
        public MethodDefinitionModel GetMethod(EntityKey key) => Method().Definition with { Key = key, Name = ".cctor" };
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            if (Intrinsics.TryGetValue(method, out intrinsic)) return true;
            intrinsic = default;
            return IsIntrinsic;
        }

        // Methods that are particular intrinsics, whatever IsIntrinsic says of the rest.
        internal Dictionary<EntityKey, RuntimeIntrinsic> Intrinsics { get; } = [];

        internal IMethodRewriteRule ReturnEpilogues { get; set; } = new UnchangedBody();
        internal IPureReferenceComparisonClassifier Classifier() => new PureReferenceComparisonClassifier(this, this, this, this, ReturnEpilogues, this);
    }

    private sealed class UnchangedBody : IMethodRewriteRule
    {
        public CilMethodBody Rewrite(CilMethodBody body) => body;
    }

    internal sealed class Comparison(ReferenceComparison? kind) : IPureReferenceComparisonClassifier
    {
        public ReferenceComparison? Classify(MethodInstanceModel method) => kind;
    }

    internal sealed class TypeComparison(bool? equal) : IClosedTypeIdentityComparer
    {
        public bool? Compare(CliTypeIdentity left, CliTypeIdentity right) => equal;
    }

    internal sealed class NoFields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => throw new InvalidOperationException("No field is read.");
    }
}
