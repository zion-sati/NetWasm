// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.EntryPoints;

// HostEventLoopExportResolver exports the event loop before anything is known of the program. Every loop starts with
// CoreLib storing its scheduler, so where no reachable code does that, the loop can never have work: without its exports the
// module leaves out what only they reach, and the host the code that runs them.
internal sealed class UnusedEventLoopRemover(IFieldRepositoryFactory fields) : IUnusedEventLoopRemover
{
    private const string SchedulerType = "PlatformServices";
    private const string SchedulerNamespace = "System.Runtime.InteropServices";
    private const string SchedulerField = "_commandScheduler";

    private readonly IFieldRepositoryFactory _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public CompilationPreparation Remove(CompilationPreparation preparation, MetadataCompilationSnapshot metadata, ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(preparation);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(program);
        // A program that takes edits, or is built without whole-program folds, records no writes: an edit may schedule work.
        if (program.FieldWrites is not { } writes || !preparation.Exports.Any(IsLoop)) return preparation;
        return writes.Written.Contains(Scheduler(metadata))
            ? preparation
            : preparation with { Exports = [.. preparation.Exports.Where(static export => !IsLoop(export))] };
    }

    private static bool IsLoop(ProgramExport export) =>
        export.Name is HostEventLoopExportResolver.RunExport or HostEventLoopExportResolver.CallbackExport;

    private EntityKey Scheduler(MetadataCompilationSnapshot metadata)
    {
        var fields = _fields.Create(metadata);
        return metadata.Types
            .Where(static type => type.Namespace == SchedulerNamespace && type.Name == SchedulerType)
            .SelectMany(static type => type.Fields)
            .Select(fields.GetField)
            .ContractMember(static field => field.Name == SchedulerField, $"{SchedulerNamespace}.{SchedulerType}", SchedulerField)
            .Key;
    }
}
