// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Writes which methods may collect or throw, and what the analysis did to bodies on what the whole program does.</summary>
internal sealed class KeptMethodFactsWriter : IKeptProgramPartWriter
{
    public void Write(ReachableProgram program, KeptProgramWriter writer)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(writer);
        writer.Many(program.UnplannedAttributeQueries, query =>
        {
            writer.String(query.Method);
            writer.Int(query.IlOffset);
            writer.String(query.Query);
            writer.String(query.Reason);
            writer.String(query.Outcome);
            writer.String(query.Remedy);
        });
        writer.Many(program.AllocatingMethods, writer.Entity);
        writer.Many(program.ConstructedAllocatingMethods, writer.String);
        writer.Many(program.ReturnsAfterCollectingMethods, writer.Entity);
        writer.Many(program.ConstructedReturnsAfterCollectingMethods, writer.String);
        writer.Many(program.ImplicitExceptions, kind => writer.Int((int)kind));
        writer.Many(program.ReducedMethods, writer.String);
        writer.Many(program.EvaluatedMethods, writer.Entity);
        writer.Optional(program.FieldWrites, writes =>
        {
            writer.Many(writes.Written, writer.Entity);
            writer.Many(writes.Instances.Everywhere, writer.Entity);
            writer.Many(writes.Instances.SomeInstantiation, writer.Entity);
            writer.Many(writes.Instances.Instantiations, writer.String);
        });
    }
}
