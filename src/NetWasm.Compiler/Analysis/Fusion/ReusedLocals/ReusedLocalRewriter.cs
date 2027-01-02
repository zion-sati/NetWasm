// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.ReusedLocals;

// Gives a new object a local of its own where the method uses one local for several things in turn, as the C# compiler does
// for the enumerators of loops that follow each other. A method with an exception filter stays as it is.
internal sealed class ReusedLocalRewriter(
    IControlFlowGraphBuilder graphs,
    ILocalUseReader uses,
    IReachingStores stores,
    IObjectStoreFinder objects,
    IStoreWebFinder webs) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ILocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IReachingStores _stores = stores ?? throw new ArgumentNullException(nameof(stores));
    private readonly IObjectStoreFinder _objects = objects ?? throw new ArgumentNullException(nameof(objects));
    private readonly IStoreWebFinder _webs = webs ?? throw new ArgumentNullException(nameof(webs));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.ExceptionRegions.Any(static region => region.Kind == CilExceptionRegionKind.Filter)) return body;
        var uses = _uses.Read(body);
        var objects = _objects.Find(body, uses);
        var reused = uses
            .Where(local => body.Locals[local.Key] == CliValueKind.ManagedReference && !body.PinnedLocals.Contains(local.Key) &&
                local.Value is { Stores.Length: > 1, Addresses.IsEmpty: true } && local.Value.Stores.Any(objects.Contains))
            .OrderBy(static local => local.Key)
            .ToArray();
        if (reused.Length == 0 || _stores.Resolve(_graphs.Build(body), reused.Select(static local => local.Key).ToHashSet()) is not { } reaching) return body;
        var instructions = body.Instructions.ToBuilder();
        var added = new List<int>();
        foreach (var (local, use) in reused)
        {
            foreach (var web in _webs.Find(body.Instructions, use, reaching))
            {
                if (web.ReadsStart || web.Stores.Length == use.Stores.Length || !web.Stores.Any(objects.Contains)) continue;
                var own = new CilOperand.Index(body.Locals.Length + added.Count);
                added.Add(local);
                foreach (var index in web.Stores.Concat(web.Loads)) instructions[index] = instructions[index] with { Operand = own };
            }
        }

        return added.Count == 0
            ? body
            : body with
            {
                Instructions = instructions.ToImmutable(),
                Locals = body.Locals.AddRange(added.Select(local => body.Locals[local])),
                LocalSignatureTypes = body.LocalSignatureTypes.AddRange(added.Select(local => body.LocalSignatureTypes[local])),
            };
    }
}
