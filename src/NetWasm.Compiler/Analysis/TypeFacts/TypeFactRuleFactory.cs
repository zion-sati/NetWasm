// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.TypeFacts;

// Composes the rules that fold what a body asks of its references' types, and the readers they share with others.
internal static class TypeFactRuleFactory
{
    // The interface is looked up only in a program that declares it: a System library may leave it out.
    public static IDynamicCastableClassifier Castables(
        ImmutableArray<TypeDefinitionModel> declared,
        ITypeFinder types,
        ITypeIdentityResolver typeIdentities,
        ITypeDefinitionResolver typeDefinitions,
        ITypeRelationshipClassifier relationships) =>
        declared.Any(type => type.FullName == DynamicCastableClassifier.CastableType)
            ? new InterfaceCastableClassifier(new DynamicCastableClassifier(types, typeIdentities, relationships), declared, typeDefinitions, typeIdentities)
            : new UndeclaredCastableClassifier();

    public static ISoleRuntimeTypeClassifier UnextendedClasses(
        ImmutableArray<TypeDefinitionModel> declared,
        ITypeDefinitionResolver typeDefinitions,
        ITypeIdentityResolver typeIdentities,
        IBaseTypeIdentityResolver bases,
        IRetypedReferenceClassifier retypedReferences)
    {
        var sealedTypes = new SoleRuntimeTypeClassifier(typeDefinitions);
        return new RetypedSoleTypeClassifier(new UnextendedClassClassifier(sealedTypes, declared, typeDefinitions, typeIdentities, bases),
            sealedTypes, retypedReferences);
    }

    public static ITypeTestDecider Decider(
        ITypeDefinitionResolver typeDefinitions,
        ITypeRelationshipClassifier relationships,
        IDynamicCastableClassifier castables,
        IRetypedReferenceClassifier retypedReferences) =>
        new RetypedTypeTestDecider(new TypeTestDecider(relationships, typeDefinitions, new NullableTypeResolver(),
            new SoleRuntimeTypeClassifier(typeDefinitions), castables), retypedReferences);

    public static ITypeFactBodyAnalyzer Analyzer(
        IControlFlowGraphBuilder graphs,
        ITypedStackValidator stacks,
        ICalledMethodResolver calledMethods,
        IFieldRepository fields)
    {
        var pushes = new PushedValueCounter(calledMethods);
        return new TypeFactBodyAnalyzer(graphs, stacks, new StackSlotOriginAnalyzer(pushes),
            new StaticReferenceTypeAnalyzer(calledMethods, fields, new SlotDeclaredTypeReader(new ArgumentTypeReader()), pushes),
            new SoleStoreFinder(), new CopyArgumentTypeReader());
    }

    public static IReferenceTypeFactReader Reader(ICalledMethodResolver calledMethods, ITypeDefinitionResolver typeDefinitions) =>
        Reader(calledMethods, new SoleRuntimeTypeClassifier(typeDefinitions));

    public static IReferenceTypeFactReader Reader(ICalledMethodResolver calledMethods, ISoleRuntimeTypeClassifier soleTypes) =>
        new ReferenceTypeFactReader(new CreatedTypeReader(calledMethods, new NullableTypeResolver()), soleTypes);

    public static IReadOnlyList<IMethodRewriteRule> Create(
        IControlFlowGraphBuilder graphs,
        ITypedStackValidator stacks,
        ICalledMethodResolver calledMethods,
        IFieldRepository fields,
        ITypeDefinitionResolver typeDefinitions,
        ITypeTestDecider decider)
    {
        var analyzer = Analyzer(graphs, stacks, calledMethods, fields);
        var facts = Reader(calledMethods, typeDefinitions);
        return
        [
            new TypeTestRewriter(analyzer, new TypeTestReader(), facts, decider),
            // What those tests do not decide by themselves, another test ahead of them can.
            new PassedTypeTestRewriter(graphs, new NonFallthroughEntryFinder(), new AddressTakenVariableFinder(),
                new FinallyStoredVariableFinder(new SlotAccessReader()),
                new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), new TypeTestReader()),
            new ExactTypeComparisonRewriter(analyzer, facts, new TypeComparisonFolder(), new BranchTargetFinder()),
        ];
    }
}
