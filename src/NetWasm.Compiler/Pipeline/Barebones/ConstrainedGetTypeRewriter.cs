// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Barebones;

// GetType() of a value whose type is a type parameter takes the value's address. It is the same as GetType() of the value in a box,
// which an object already is, and that is what ExactTypeTestRewriter reads.
internal sealed class ConstrainedGetTypeRewriter(ILibraryCallReader calls) : IMethodRewriteRule
{
    private readonly ILibraryCallReader _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        ImmutableArray<CilInstruction>.Builder? rewritten = null;
        for (var index = body.Instructions.Length - 2; index >= 0; index--)
        {
            var prefix = body.Instructions[index];
            if (prefix.Operation != CilOperation.Constrained || _calls.MethodName(body.Instructions[index + 1]) != "GetType") continue;
            rewritten ??= body.Instructions.ToBuilder();
            // The prefix is six bytes long, so there is an offset for each.
            rewritten[index] = prefix with { Operation = CilOperation.LoadObject, NextOffset = prefix.Offset + 1 };
            rewritten.Insert(index + 1, prefix with { Operation = CilOperation.Box, Offset = prefix.Offset + 1, OriginalOffset = prefix.SourceOffset });
        }
        return rewritten is null ? body : body with { Instructions = rewritten.ToImmutable() };
    }
}
