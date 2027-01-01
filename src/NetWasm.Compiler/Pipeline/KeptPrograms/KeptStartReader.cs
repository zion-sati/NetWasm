// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Reads where the program starts, and what runs or holds its values before its code does.</summary>
internal sealed class KeptStartReader(IMethodRepository methods) : IKeptProgramPartReader
{
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public ReachableProgram Read(ReachableProgram program, KeptProgramReader reader)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(reader);
        return program with
        {
            Barebones = reader.Bool(),
            BarebonesExceptions = reader.Bool(),
            EntryPoint = reader.Bool() ? _methods.GetMethod(reader.Entity()) : null,
            Exports = reader.Many(() => new ProgramExport(reader.String(), reader.Entity())),
            ModuleInitializers = reader.Many(reader.Entity),
            StaticInitializers = reader.Many(reader.Entity),
            ConstructedStaticInitializers = reader.Many(reader.String),
            PreinitializedTypes = reader.Pairs(reader.Entity, () => new PreinitializedType(reader.Entity(), reader.Many(() => ReadField(reader)))),
            StringLiterals = [.. reader.Many(reader.String)],
        };
    }

    private static PreinitializedField ReadField(KeptProgramReader reader) => new(reader.Entity(), reader.Type(), new(
        (CliValueKind)reader.Int(), reader.Long(), BitConverter.Int64BitsToDouble(reader.Long()), reader.OptionalString()));
}
