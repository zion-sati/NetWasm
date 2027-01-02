// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

internal sealed class MadeObjectReader(IReplaceableObjectTypeReader types) : IMadeObjectReader
{
    private readonly IReplaceableObjectTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));

    public ImmutableArray<MadeObject> Read(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return
        [
            .. body.Instructions.Select((instruction, index) => (Index: index, instruction.LineOffset, Type: _types.Read(instruction)))
                .Where(static made => made.Type is not null).Select(static made => new MadeObject(made.Index, made.LineOffset, made.Type!.CanonicalName)),
        ];
    }
}
