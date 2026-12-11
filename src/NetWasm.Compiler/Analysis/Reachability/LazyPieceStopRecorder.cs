// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Splitting;

namespace NetWasm.Compiler.Analysis.Reachability;

internal interface ILazyPieceStopRecorder
{
    void Record(ReachabilitySession session, MethodInstanceModel method);
}

// Code splitting (docs/code-splitting.md): a piece's stand-ins call LazyModuleHost.NotLoaded while the piece is not
// loaded, and no IL calls it. A program reaches LazyModuleHost.LoadFromHostAsync only when it loads a piece and the
// build splits (without splitting the IsSupported switch folds it away), so reaching that method roots NotLoaded, and
// every other program pays nothing. The check is one string comparison per reached method.
internal sealed class LazyPieceStopRecorder(
    ITypeRepository types,
    IMethodRepository methods,
    IMethodInstanceResolver methodInstances,
    ISymbolFormatter symbols) : ILazyPieceStopRecorder
{
    private MethodInstanceModel? _notLoaded;

    public void Record(ReachabilitySession session, MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(method);
        if (method.Definition.Name != CodeSplittingLibrary.LoadFromHost)
        {
            return;
        }
        var host = types.GetTypeDefinition(method.Definition.DeclaringType);
        if (host.Namespace != CodeSplittingLibrary.Namespace || host.Name != CodeSplittingLibrary.LazyModuleHost)
        {
            return;
        }
        _notLoaded ??= Resolve(host);
        session.EnqueueGenerated(_notLoaded);
    }

    private MethodInstanceModel Resolve(TypeDefinitionModel host)
    {
        var notLoaded = host.Methods.Select(methods.GetMethod)
            .SingleOrDefault(candidate => candidate.Name == CodeSplittingLibrary.NotLoaded) ??
            throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.CompilerInvariant,
                "code splitting: the core library's NetWasm.Splitting.LazyModuleHost lacks NotLoaded, which a split " +
                "build's stand-ins call."));
        return methodInstances.ResolveMethodInstance(
            notLoaded.Key.Assembly,
            notLoaded.Key.MetadataToken,
            symbols.Format(notLoaded),
            0,
            new CliGenericContext(ImmutableArray<CliTypeIdentity>.Empty, []));
    }
}
