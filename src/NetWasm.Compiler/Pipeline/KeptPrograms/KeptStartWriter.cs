// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Writes where the program starts, and what runs or holds its values before its code does.</summary>
internal sealed class KeptStartWriter : IKeptProgramPartWriter
{
    public void Write(ReachableProgram program, KeptProgramWriter writer)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(writer);
        writer.Bool(program.Barebones);
        writer.Bool(program.BarebonesExceptions);
        writer.Bool(program.EntryPoint is not null);
        if (program.EntryPoint is { } entry) writer.Entity(entry.Key);
        writer.Many(program.Exports, export =>
        {
            writer.String(export.Name);
            writer.Entity(export.Method);
        });
        writer.Many(program.ModuleInitializers, writer.Entity);
        writer.Many(program.StaticInitializers, writer.Entity);
        writer.Many(program.ConstructedStaticInitializers, writer.String);
        writer.Pairs(program.PreinitializedTypes, writer.Entity, type =>
        {
            writer.Entity(type.Owner);
            writer.Many(type.Fields, field => Write(field, writer));
        });
        writer.Many(program.StringLiterals, writer.String);
    }

    private static void Write(PreinitializedField field, KeptProgramWriter writer)
    {
        writer.Entity(field.Field);
        writer.Type(field.Storage);
        writer.Int((int)field.Value.Kind);
        writer.Long(field.Value.Integer);
        writer.Long(BitConverter.DoubleToInt64Bits(field.Value.Real));
        writer.String(field.Value.Literal);
    }
}
