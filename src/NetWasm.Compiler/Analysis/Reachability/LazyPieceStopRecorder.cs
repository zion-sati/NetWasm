// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Splitting;

namespace NetWasm.Compiler.Analysis.Reachability;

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
    private readonly ITypeRepository _types = types ??
        throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ??
        throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _methodInstances = methodInstances ??
        throw new ArgumentNullException(nameof(methodInstances));
    private readonly ISymbolFormatter _symbols = symbols ??
        throw new ArgumentNullException(nameof(symbols));

    private MethodInstanceModel? _notLoaded;

    public void Record(ReachabilitySession session, MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(method);
        if (method.Definition.Name != CodeSplittingLibrary.LoadFromHost)
        {
            return;
        }
        var host = _types.GetTypeDefinition(method.Definition.DeclaringType);
        if (host.Namespace != CodeSplittingLibrary.Namespace || host.Name != CodeSplittingLibrary.LazyModuleHost)
        {
            return;
        }
        _notLoaded ??= Resolve(host);
        session.EnqueueGenerated(_notLoaded);
    }

    private MethodInstanceModel Resolve(TypeDefinitionModel host)
    {
        // A split build's stand-ins call it.
        var notLoaded = host.Methods.Select(_methods.GetMethod).ContractMember(
            static candidate => candidate.Name == CodeSplittingLibrary.NotLoaded,
            $"{CodeSplittingLibrary.Namespace}.{CodeSplittingLibrary.LazyModuleHost}", CodeSplittingLibrary.NotLoaded);
        return _methodInstances.ResolveMethodInstance(
            notLoaded.Key.Assembly,
            notLoaded.Key.MetadataToken,
            _symbols.Format(notLoaded),
            0,
            new CliGenericContext(ImmutableArray<CliTypeIdentity>.Empty, []));
    }
}
