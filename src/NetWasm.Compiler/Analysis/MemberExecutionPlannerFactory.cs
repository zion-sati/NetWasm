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
        IDelegateTypeRecognizer delegateTypes,
        ITypeFinder typeFinder,
        IMethodRepository methods,
        IMethodInstanceResolver methodInstances,
        ISymbolFormatter symbols,
        INullableTypeResolver nullableTypes,
        ITypeDefinitionResolver typeDefinitions)
    {
        var structs = new SupportedStructChecker(nullableTypes, typeDefinitions);
        var parameters = new SupportedParameterChecker(structs, nullableTypes);
        var owners = new SupportedOwnerChecker(structs);
        return new(
            demands,
            new MemberCalleeResolver(
                nullableTypes,
                new StringCreationMethodResolver(typeFinder, methods, methodInstances, symbols),
                new NullableCreationMethodResolver(typeDefinitions, methods, methodInstances, symbols)),
            new MemberMethodSupportChecker(
                new ConcreteDelegateTypeRecognizer(delegateTypes, typeDefinitions), parameters,
                new ConstructibleTypeChecker(structs, typeDefinitions),
                new SupportedReceiverChecker(owners, parameters, nullableTypes)),
            new MemberFieldSupportChecker(owners, parameters),
            new DelegateInvokeSupportChecker(delegateTypes, nullableTypes),
            new MemberSupportTargetResolver(typeFinder, methods, methodInstances, symbols));
    }
}
