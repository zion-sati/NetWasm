// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// Reads each callee's IL once for the compile, and finds an argument's uses when first asked.
internal sealed class CalleeArgumentUseReader(
    ICalleeMethodBodyReader bodies,
    IKnownValueBodyAnalyzer analyzer,
    IKnownArgumentUseFinder uses) : ICalleeArgumentUseReader
{
    private readonly ICalleeMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IKnownValueBodyAnalyzer _analyzer = analyzer ?? throw new ArgumentNullException(nameof(analyzer));
    private readonly IKnownArgumentUseFinder _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly ConcurrentDictionary<string, KnownValueBody?> _callees = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<(string Callee, int Argument), ImmutableArray<KnownArgumentUse>> _found = new();

    public ImmutableArray<KnownArgumentUse> Read(MethodInstanceModel callee, int argument)
    {
        ArgumentNullException.ThrowIfNull(callee);
        return _found.GetOrAdd((callee.CanonicalName, argument), _ => Find(callee, argument));
    }

    private ImmutableArray<KnownArgumentUse> Find(MethodInstanceModel callee, int argument) =>
        _callees.GetOrAdd(callee.CanonicalName, _ => Analyze(callee)) is { } analyzed &&
        _uses.Find(analyzed.Body, analyzed.Validated, analyzed.Origins, argument) is { IsDefault: false } found
            ? [.. found.Where(use => analyzed.ReadsEntryValue(use.Load))]
            : [];

    private KnownValueBody? Analyze(MethodInstanceModel callee) =>
        _bodies.TryReadMethodBody(callee, out var body) &&
        body.Instructions.Any(static instruction => instruction.Operation == CilOperation.Return)
            ? _analyzer.Analyze(body, Enumerable.Range(0, callee.ArgumentCount))
            : null;
}
