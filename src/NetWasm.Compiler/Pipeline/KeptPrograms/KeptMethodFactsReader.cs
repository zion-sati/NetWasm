// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Reads which methods may collect or throw, and what the analysis did to bodies on what the whole program does.</summary>
internal sealed class KeptMethodFactsReader : IKeptProgramPartReader
{
    public ReachableProgram Read(ReachableProgram program, KeptProgramReader reader)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(reader);
        return program with
        {
            UnplannedAttributeQueries = reader.Many(() => new UnplannedAttributeQuery(reader.String(), reader.Int(), reader.String(), reader.String(),
                reader.String(), reader.String())),
            AllocatingMethods = [.. reader.Many(reader.Entity)],
            ConstructedAllocatingMethods = [.. reader.Many(reader.String)],
            ReturnsAfterCollectingMethods = [.. reader.Many(reader.Entity)],
            ConstructedReturnsAfterCollectingMethods = [.. reader.Many(reader.String)],
            ImplicitExceptions = [.. reader.Many(() => (ManagedExceptionKind)reader.Int())],
            ReducedMethods = [.. reader.Many(reader.String)],
            EvaluatedMethods = [.. reader.Many(reader.Entity)],
            FieldWrites = reader.Optional(() => new Analysis.Constants.ProgramFieldWrites([.. reader.Many(reader.Entity)],
                new([.. reader.Many(reader.Entity)], [.. reader.Many(reader.Entity)], [.. reader.Many(reader.String)]))),
        };
    }
}
