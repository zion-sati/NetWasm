// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Warnings;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class WarningObstacleFinder(IProgramWarningCollector warnings) : IWarningObstacleFinder
{
    private readonly IProgramWarningCollector _warnings = warnings ?? throw new ArgumentNullException(nameof(warnings));

    public string? Find(EditedMethods analyzed, ImmutableArray<ProgramWarning> kept, ISymbolFormatter symbols, CompilationPreparation preparation)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        ArgumentNullException.ThrowIfNull(symbols);
        ArgumentNullException.ThrowIfNull(preparation);
        var edited = analyzed.Methods.Select(method => symbols.Format(method.Method.Definition)).ToHashSet(StringComparer.Ordinal);
        if (kept.FirstOrDefault(warning => edited.Contains(warning.Method)) is { } had) return $"the last compile warned of {had.Method} ({had.Id})";
        if (_warnings.Collect(Program(analyzed), symbols, preparation) is [var has, ..]) return $"the compiler warns of {has.Method} ({has.Id})";
        // The reductions took the queries they answer. Whether the program answers another one, and what the build says of
        // it, depends on the types of the whole program.
        return analyzed.Methods.FirstOrDefault(static method => method.Body.Facts.Instructions.Any(IsQuery)) is { } asking
            ? $"{symbols.Format(asking.Method.Definition)} asks for attributes, which only a full compile answers or warns of"
            : null;
    }

    private static bool IsQuery(CilInstruction instruction) =>
        instruction.Operand is CilOperand.MethodInstance { Value: var called } && AttributeQueryApis.IsQuery(called);

    // The edited methods alone, as they are written: a reduction may have taken what a warning is about.
    private static ReachableProgram Program(EditedMethods analyzed) => new(null,
        ProgramCollections.EmptyDictionary<EntityKey, ManagedMethodBody>(), ProgramCollections.EmptySet<EntityKey>(),
        ProgramCollections.EmptySet<EntityKey>(), [], [], [], [], ImmutableDictionary<EntityKey, MethodRootMap>.Empty,
        ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, [])
    {
        ConstructedMethods = analyzed.Written.ToDictionary(static body => body.Method.CanonicalName, StringComparer.Ordinal)
            .ToProgramDictionary(StringComparer.Ordinal),
    };
}
