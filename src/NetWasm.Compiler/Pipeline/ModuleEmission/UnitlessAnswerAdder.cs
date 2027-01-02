// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal sealed class UnitlessAnswerAdder : IUnitlessAnswerAdder
{
    public UnitKeptLayouts Add(UnitKeptLayouts layouts, IEnumerable<ImmutableArray<UnitDependency>> asked)
    {
        ArgumentNullException.ThrowIfNull(layouts);
        ArgumentNullException.ThrowIfNull(asked);
        var answers = new Dictionary<(UnitQueryKind Kind, string Key), ReadOnlyMemory<byte>>(layouts.Answers);
        foreach (var query in asked.SelectMany(static one => one))
        {
            if (answers.ContainsKey((query.Kind, query.Key)) || UnitAnswerCodec.Encode(query.Kind, query.Key, query.Value) is not { } answer) continue;
            answers.Add((query.Kind, query.Key), answer.Tail.IsEmpty ? answer.Head : (byte[])[.. answer.Head.Span, .. answer.Tail.Span]);
        }
        return new(answers);
    }
}
