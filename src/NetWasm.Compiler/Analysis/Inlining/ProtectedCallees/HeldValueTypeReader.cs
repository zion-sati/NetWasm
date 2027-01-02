// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks;

namespace NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;

// Types a body's stack once, however many of its calls ask.
internal sealed class HeldValueTypeReader(ICilStackTypeResolver stacks) : IHeldValueTypeReader
{
    private readonly ICilStackTypeResolver _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly ConditionalWeakTable<CilMethodBody, Types> _bodies = [];

    public ImmutableArray<CliTypeIdentity?>? Read(InliningCaller caller, int index)
    {
        ArgumentNullException.ThrowIfNull(caller);
        var types = _bodies.GetValue(caller.Body, body => new(_stacks.Resolve(caller.Method, body))).Before;
        return types is not null && types.TryGetValue(caller.Body.Instructions[index].Offset, out var stack) ? stack : null;
    }

    private sealed record Types(IReadOnlyDictionary<int, ImmutableArray<CliTypeIdentity?>>? Before);
}
