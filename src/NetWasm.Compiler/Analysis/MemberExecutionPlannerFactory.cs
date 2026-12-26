// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Analysis.MemberExecution;

namespace NetWasm.Compiler.Analysis;

internal static class MemberExecutionPlannerFactory
{
    public static MemberExecutionPlanner Create(
        IMemberExecutionDemandClassifier demands,
        IRuntimeIntrinsicRegistry intrinsics,
        IDelegateTypeRecognizer delegateTypes,
        ITypeFinder typeFinder,
        IMethodRepository methods,
        IMethodInstanceResolver methodInstances,
        ISymbolFormatter symbols,
        INullableTypeResolver nullableTypes,
        ITypeDefinitionResolver typeDefinitions,
        IFieldRepository fields)
    {
        var structs = new SupportedStructChecker(nullableTypes, typeDefinitions);
        var parameters = new SupportedParameterChecker(structs, nullableTypes);
        var owners = new SupportedOwnerChecker(structs);
        var results = new SupportedResultChecker(
            parameters, nullableTypes, new ReferenceFreeStructChecker(typeDefinitions, fields));
        return new(
            demands,
            new MemberMethodSupportChecker(
                intrinsics, delegateTypes, parameters, new ConstructibleTypeChecker(structs, typeDefinitions),
                new SupportedReceiverChecker(owners, parameters, nullableTypes), results),
            new MemberFieldSupportChecker(owners, parameters),
            new DelegateInvokeSupportChecker(delegateTypes, nullableTypes),
            new MemberSupportTargetResolver(typeFinder, methods, methodInstances, symbols));
    }
}
