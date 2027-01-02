// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The names of a type's own members would not do: with variance an added IEnumerable<Added> answers calls of
// IEnumerable<object>. So the index of the whole program's calls says who answers what.
internal sealed class AnsweredDeclarationFinder(IDispatchCandidateIndexFactory candidates, IDispatchTargetResolver targets) : IAnsweredDeclarationFinder
{
    private readonly IDispatchCandidateIndexFactory _candidates = candidates ?? throw new ArgumentNullException(nameof(candidates));
    private readonly IDispatchTargetResolver _targets = targets ?? throw new ArgumentNullException(nameof(targets));

    public ImmutableArray<AnsweredDeclaration> Find(IReadOnlyCollection<MethodInstanceModel> declarations, IReadOnlyCollection<CliTypeIdentity> types)
    {
        ArgumentNullException.ThrowIfNull(declarations);
        ArgumentNullException.ThrowIfNull(types);
        var index = _candidates.Create();
        foreach (var type in types) index.Index(new DispatchReceiverCandidate(type));
        return
        [
            .. declarations.DistinctBy(static declaration => declaration.CanonicalName)
                .OrderBy(static declaration => declaration.CanonicalName, StringComparer.Ordinal)
                .Select(declaration => new AnsweredDeclaration(declaration, Answers(index, declaration)))
                .Where(static answered => !answered.Targets.IsEmpty),
        ];
    }

    private ImmutableArray<DispatchTargetModel> Answers(IDispatchCandidateIndex index, MethodInstanceModel declaration) =>
    [
        .. index.Index(new DispatchDeclarationCandidate(declaration.CanonicalName, new(declaration.CanonicalName, 0, declaration, CilOperation.CallVirtual)))
            .Select(candidate => _targets.Resolve(declaration, candidate.Receiver)).OfType<DispatchTargetModel>()
            .OrderBy(static target => target.ReceiverType.CanonicalName, StringComparer.Ordinal),
    ];
}
