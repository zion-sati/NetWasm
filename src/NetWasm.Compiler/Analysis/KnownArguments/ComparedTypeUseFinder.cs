// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// The uses another finder gives, with an argument passed to GetType to compare its class named as that comparison.
internal sealed class ComparedTypeUseFinder(IKnownArgumentUseFinder uses, IComparedTypeReader comparedTypes) : IKnownArgumentUseFinder
{
    private readonly IKnownArgumentUseFinder _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IComparedTypeReader _comparedTypes = comparedTypes ?? throw new ArgumentNullException(nameof(comparedTypes));

    public ImmutableArray<KnownArgumentUse> Find(
        CilMethodBody body, ValidatedControlFlowGraph validated, StackSlotOrigins origins, int argument)
    {
        ArgumentNullException.ThrowIfNull(body);
        var found = _uses.Find(body, validated, origins, argument);
        return found.IsDefault ? found : [.. found.Select(use =>
            use.Kind == KnownArgumentUseKind.PassedOn && _comparedTypes.Read(body.Instructions, use.Reader) is { } compared
                ? new(KnownArgumentUseKind.TypeComparison, use.Load, use.Reader, Tested: compared)
                : use)];
    }
}
