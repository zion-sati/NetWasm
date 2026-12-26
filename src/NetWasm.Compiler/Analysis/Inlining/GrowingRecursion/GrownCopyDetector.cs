// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.GenericCycles;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.GrowingRecursion;

// Node<T>.Depth, which makes a Node<Left<T>> and calls its Depth, comes back to itself with a larger type each time, so
// inlining it never uses up the calls. A larger instantiation alone tells nothing: lists.SelectMany(list => list) between
// two Wheres reaches Where<List<int>>'s MoveNext inside Where<int>'s, whose sources the query gave it. Only code that
// writes the method's own type around its parameter, or hands the parameter to code that does, goes on by itself.
internal sealed class GrownCopyDetector(IInstantiationGrowthDetector growth, IBuiltDefinitionReader definitions) : IGrownCopyDetector
{
    private readonly IInstantiationGrowthDetector _growth = growth ?? throw new ArgumentNullException(nameof(growth));
    private readonly IBuiltDefinitionReader _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));

    public bool Detect(MethodInstanceModel callee, MethodInstanceModel copy, InlineChain? inner)
    {
        ArgumentNullException.ThrowIfNull(callee);
        ArgumentNullException.ThrowIfNull(copy);
        if (callee.Definition.Key != copy.Definition.Key || !_growth.Detect(Arguments(callee), Arguments(copy), named: null)) return false;
        if (_definitions.Read(copy).Contains(callee)) return true;
        for (var link = inner; link is not null && !ReferenceEquals(link.Copied, copy); link = link.Outer)
        {
            if (link.Copied is { } between && _definitions.Read(between).Contains(callee)) return true;
        }

        return false;
    }

    private static ImmutableArray<CliTypeIdentity> Arguments(MethodInstanceModel method) =>
        [.. method.DeclaringType.TypeArguments, .. method.MethodArguments];
}
