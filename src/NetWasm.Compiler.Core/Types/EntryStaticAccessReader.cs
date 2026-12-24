// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Core.Types;

// The entry checks are ldsflda; pop pairs from the body's first instruction (BeforeFieldInitEntryInitializer writes
// them); the first other instruction ends them.
public sealed class EntryStaticAccessReader(IStaticFieldAccessClassifier accesses) : IEntryStaticAccessReader
{
    private readonly IStaticFieldAccessClassifier _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));

    public ImmutableArray<CilInstruction> Read(ImmutableArray<CilInstruction> body)
    {
        var found = ImmutableArray.CreateBuilder<CilInstruction>();
        for (var index = 0; index < body.Length - 1 &&
             body[index].Operation == CilOperation.LoadStaticFieldAddress && _accesses.Classify(body[index]) &&
             body[index + 1].Operation == CilOperation.Pop; index += 2)
        {
            found.Add(body[index]);
        }
        return found.ToImmutable();
    }
}
