// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// Keeps what each method's calls pass while its body, what its calls' references come from, and which of them are not
// null stay the same (ReferenceCallSources), which is all the collector reads. With verifies (the compile's
// VerifyRoundReuse), every method's calls kept are checked against those collected again.
internal sealed class RememberingCallArgumentConstantCollector(
    ICallArgumentConstantCollector arguments,
    IReferenceCallSourceReader sources,
    bool verifies = false) : ICallArgumentConstantCollector
{
    private readonly ICallArgumentConstantCollector _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly IReferenceCallSourceReader _sources = sources ?? throw new ArgumentNullException(nameof(sources));

    // By the method's canonical name: its last body's.
    private readonly ConcurrentDictionary<string, Collected> _collected = new(StringComparer.Ordinal);

    public ImmutableArray<ConstantCallEvaluation> Collect(ManagedMethodBody method, NonNullCalls nonNull)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(nonNull);
        var name = method.Method.CanonicalName;
        var known = _collected.TryGetValue(name, out var last) && ReferenceEquals(last.Method, method) ? last : null;
        var sources = _sources.Read(method, nonNull.Sites, known?.Sources);
        if (known is not null && ReferenceEquals(sources, known.Sources) &&
            sources.Calls.Select(nonNull.Returns).SequenceEqual(known.NonNull))
        {
            if (verifies && !Same(known.Calls, _arguments.Collect(method, nonNull)))
                throw new InvalidOperationException($"the arguments kept for the calls of {name} differ from those collected again");
            return known.Calls;
        }
        var calls = _arguments.Collect(method, nonNull);
        _collected[name] = new(method, sources, [.. sources.Calls.Select(nonNull.Returns)], calls);
        return calls;
    }

    private static bool Same(ImmutableArray<ConstantCallEvaluation> kept, ImmutableArray<ConstantCallEvaluation> fresh) =>
        kept.Length == fresh.Length && kept.Zip(fresh).All(static pair =>
            pair.First.Method.CanonicalName == pair.Second.Method.CanonicalName &&
            pair.First.DispatchSite == pair.Second.DispatchSite && pair.First.Arguments.SequenceEqual(pair.Second.Arguments) &&
            Forwarded(pair.First).SequenceEqual(Forwarded(pair.Second)));

    private static ImmutableArray<int> Forwarded(ConstantCallEvaluation call) =>
        call.ForwardedParameters.IsDefault ? [] : call.ForwardedParameters;

    // NonNull: whether each of the sources' calls gives a reference that is not null.
    private sealed record Collected(ManagedMethodBody Method, ReferenceCallSources Sources, ImmutableArray<bool> NonNull,
        ImmutableArray<ConstantCallEvaluation> Calls);
}
