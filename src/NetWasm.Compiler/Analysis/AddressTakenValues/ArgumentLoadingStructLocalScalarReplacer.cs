// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using System;
using NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;
using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

// Splits struct locals as the replacer it decorates does, with each struct a call takes loaded right before the call. In
// `Copy(text[..length], destination[..length])` the first span is on the stack while the second is computed and its bounds
// are checked, and a value that waits there while code branches is one in memory. Loaded after that, it goes to the call by
// its fields, and the local that holds it splits.
internal sealed class ArgumentLoadingStructLocalScalarReplacer(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IStackValueOriginAnalysis origins,
    IWaitingStructDetector structs,
    IJoinedStructKeeper joins,
    IComputedArgumentKeeper arguments,
    IWaitingStructLoadFinder loads,
    IStructLocalScalarReplacer replacer,
    bool enabled) : IStructLocalScalarReplacer
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IStackValueOriginAnalysis _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IWaitingStructDetector _structs = structs ?? throw new ArgumentNullException(nameof(structs));
    private readonly IJoinedStructKeeper _joins = joins ?? throw new ArgumentNullException(nameof(joins));
    private readonly IComputedArgumentKeeper _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly IWaitingStructLoadFinder _loads = loads ?? throw new ArgumentNullException(nameof(loads));
    private readonly IStructLocalScalarReplacer _replacer = replacer ?? throw new ArgumentNullException(nameof(replacer));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return _replacer.Rewrite(enabled && _structs.Detect(body) ? Moved(body) : body);
    }

    private CilMethodBody Moved(CilMethodBody body)
    {
        var addressed = Addressed(body);
        var joined = _joins.Keep(addressed);
        if (!ReferenceEquals(joined, body)) (body, addressed) = (joined, Addressed(joined));
        var kept = _arguments.Keep(addressed);
        if (!ReferenceEquals(kept, body)) (body, addressed) = (kept, Addressed(kept));
        var moved = _loads.Find(addressed);
        if (moved.IsEmpty) return body;
        var replacements = body.Instructions.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
        foreach (var load in moved) replacements[load.Load].Clear();
        foreach (var place in moved.GroupBy(static load => load.Before))
        {
            replacements[place.Key].InsertRange(0, place.Select(load => RenumberedInstructions.Copy(body.Instructions[load.Load], body.Instructions[load.Load].Operand)));
        }
        return RenumberedInstructions.Splice(body, replacements);
    }

    private AddressedBody Addressed(CilMethodBody body)
    {
        var validated = _stacks.Validate(_graphs.Build(body));
        return new(body, validated, _origins.Analyze(validated));
    }
}
