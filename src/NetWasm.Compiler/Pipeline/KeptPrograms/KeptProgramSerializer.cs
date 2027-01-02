// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>The program as its parts write it, one after the other.</summary>
internal sealed class KeptProgramSerializer(IKeptProgramPartWriterFactory parts) : IKeptProgramSerializer
{
    // Changes when a part does.
    internal const int Version = 12;

    private readonly IKeptProgramPartWriterFactory _parts = parts ?? throw new ArgumentNullException(nameof(parts));

    public void Serialize(ReachableProgram program, IRuntimeIntrinsicRegistry intrinsics, KeptProgramWriter writer)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(intrinsics);
        ArgumentNullException.ThrowIfNull(writer);
        writer.Int(Version);
        foreach (var part in _parts.Create(intrinsics)) part.Write(program, writer);
    }
}
