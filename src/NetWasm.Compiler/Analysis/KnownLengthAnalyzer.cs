// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class KnownLengthAnalyzer(
    ITypedStackValidator stacks,
    IReachingStores localStores,
    IAddressTakenLocalFinder addressTaken,
    IStringLengthCallClassifier stringLengths) : IKnownLengthAnalyzer
{
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IReachingStores _localStores = localStores ?? throw new ArgumentNullException(nameof(localStores));
    private readonly IAddressTakenLocalFinder _addressTaken = addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));
    private readonly IStringLengthCallClassifier _stringLengths = stringLengths ?? throw new ArgumentNullException(nameof(stringLengths));

    public KnownLengths Analyze(CilMethodBody body, ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(graph);
        return new(new StackSlotProducers(body, _stacks.Validate(graph).InstructionEntryStacks), graph,
            _localStores.Resolve(graph, Followed(body)), _stringLengths);
    }

    // The integer and reference locals whose address the body never takes, so only their stores write them.
    private HashSet<int> Followed(CilMethodBody body)
    {
        var followed = Enumerable.Range(0, body.Locals.Length)
            .Where(local => body.Locals[local] is
                CliValueKind.I4 or CliValueKind.I8 or CliValueKind.NativeInt or CliValueKind.ManagedReference)
            .ToHashSet();
        followed.ExceptWith(_addressTaken.Find(body));
        return followed;
    }
}
