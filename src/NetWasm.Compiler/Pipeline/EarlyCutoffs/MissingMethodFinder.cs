// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class MissingMethodFinder(ICalledMethodReader calls, IAppendableMethodClassifier appendable) : IMissingMethodFinder
{
    private readonly ICalledMethodReader _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IAppendableMethodClassifier _appendable = appendable ?? throw new ArgumentNullException(nameof(appendable));

    public ImmutableArray<WrittenMethod> Find(EditedMethods callers, UnitProgramFacts program,
        IReadOnlySet<InputFingerprint> items, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(callers);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(metadata);
        // Only a hot-reload build's analyses have items, and most edits add none the program lacks.
        var missing = callers.Methods.Where(caller => !caller.Items.All(items.Contains))
            .SelectMany(caller => _calls.Read(caller, callers.Sites, metadata.Methods))
            .Where(call => !items.Contains(call.Item) && !program.Has(call.Method.Key, call.Constructed))
            .DistinctBy(static call => new WrittenMethod(call.Method.Key, call.Constructed).Key)
            .Where(call => _appendable.IsAppendable(call.Method, call.Constructed, metadata)).ToArray();
        if (missing.Length == 0) return [];
        // The first method of an assembly brings the assembly's module initializer.
        var assemblies = program.DirectMethods.Keys.Select(static key => key.Assembly.Name).ToHashSet(StringComparer.Ordinal);
        return [.. missing.Where(call => assemblies.Contains(call.Method.Key.Assembly.Name))
            .Select(static call => new WrittenMethod(call.Method.Key, call.Constructed))];
    }
}
