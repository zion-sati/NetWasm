// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>The program as its parts read it, in the order they were written.</summary>
internal sealed class KeptProgramDeserializer(IEnumerable<IKeptProgramPartReader> parts) : IKeptProgramDeserializer
{
    private readonly ImmutableArray<IKeptProgramPartReader> _parts = [.. parts ?? throw new ArgumentNullException(nameof(parts))];

    public ReachableProgram Deserialize(KeptProgramReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        if (reader.Int() != KeptProgramSerializer.Version) throw new InvalidDataException("The kept program is another version's.");
        var empty = new ReachableProgram(null, ProgramCollections.EmptyDictionary<EntityKey, ControlFlow.ManagedMethodBody>(),
            ProgramCollections.EmptySet<EntityKey>(), ProgramCollections.EmptySet<EntityKey>(), [], [], [], [],
            ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, []);
        return _parts.Aggregate(empty, (program, part) => part.Read(program, reader));
    }
}
