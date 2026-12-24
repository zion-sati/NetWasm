// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

// The managed optimizer moves field reads past a static access it takes to run no initializer
// (IStaticAccessInitializerClassifier). Every type initializer the built program keeps, and so checks at its type's
// static accesses, must be one the classifier takes to run, or a moved read could miss what the initializer stores.
// A program that disagrees fails the build.
internal sealed class StaticAccessInitializerAgreementProgramBuilder(
    IReachableProgramBuilder inner,
    IMethodRepository methods,
    IStaticAccessInitializerClassifier initializers) : IReachableProgramBuilder
{
    private readonly IReachableProgramBuilder _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IStaticAccessInitializerClassifier _initializers =
        initializers ?? throw new ArgumentNullException(nameof(initializers));

    public ReachableProgram Build(
        MethodDefinitionModel? entryPoint,
        ImmutableArray<ProgramExport> exports,
        ReachabilityLedgerSnapshot state,
        IDelegateTypeRecognizer delegateTypes,
        ITypeTestPlanner typeTestPlanner)
    {
        var program = _inner.Build(entryPoint, exports, state, delegateTypes, typeTestPlanner);
        foreach (var initializer in program.StaticInitializers)
        {
            if (program.PreinitializedTypes.ContainsKey(initializer)) continue;
            var type = _methods.GetMethod(initializer).DeclaringType;
            if (!_initializers.MayRunInitializer(type))
            {
                throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.RuntimeContract,
                    $"the program keeps type initializer '{initializer}', which the optimizer took to run nowhere"));
            }
        }
        return program;
    }
}
