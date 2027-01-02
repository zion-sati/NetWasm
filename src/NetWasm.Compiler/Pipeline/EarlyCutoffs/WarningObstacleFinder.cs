// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.Warnings;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// The last compile's warnings are kept and repeated, so one of a method that the edit left as it is, and that is only compiled again,
// stays. All but one kind read nothing but the method's own code and the members it names. Whether an attribute query is answered
// (NW1019) depends on the types of the whole program.
internal sealed class WarningObstacleFinder(IProgramWarningCollector warnings) : IWarningObstacleFinder
{
    private readonly IProgramWarningCollector _warnings = warnings ?? throw new ArgumentNullException(nameof(warnings));

    public string? Find(EditedMethods analyzed, ImmutableArray<ProgramWarning> kept, CompilationInputChanges changes, ISymbolFormatter symbols,
        CompilationPreparation preparation)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(symbols);
        ArgumentNullException.ThrowIfNull(preparation);
        var changed = changes.Assemblies.SelectMany(static assembly => assembly.ChangedBodies.Concat(assembly.Added).Concat(assembly.Returned)
            .Select(token => new EntityKey(new(assembly.Name), token))).ToHashSet();
        var edited = analyzed.Methods.Where(method => changed.Contains(method.Method.Definition.Key))
            .Select(method => symbols.Format(method.Method.Definition)).ToHashSet(StringComparer.Ordinal);
        if (kept.FirstOrDefault(warning => edited.Contains(warning.Method)) is { } had) return $"the last compile warned of {had.Method} ({had.Id})";
        if (_warnings.Collect(Program(analyzed), symbols, preparation).FirstOrDefault(warning => !kept.Contains(warning)) is { } has) return $"the compiler warns of {has.Method} ({has.Id})";
        // The reductions took the queries they answer. Whether the program answers another one, and what the build says of
        // it, depends on the types of the whole program.
        return analyzed.Methods.FirstOrDefault(method => method.Body.Facts.Instructions.Any(IsQuery) && !KeepsItsQueries(method, symbols.Format(method.Method.Definition), edited, kept)) is { } asking
            ? $"{symbols.Format(asking.Method.Definition)} asks for attributes, which only a full compile answers or warns of"
            : null;
    }

    // The last compile told of each query it left, by the name of the definition, so the instantiations of one are not told apart.
    private static bool KeepsItsQueries(ReachableMethodAnalysis method, string name, HashSet<string> edited, ImmutableArray<ProgramWarning> kept) =>
        !method.Method.IsConstructed && !edited.Contains(name) &&
        method.Body.Facts.Instructions.Count(IsQuery) == kept.Count(warning => warning.Code == DiagnosticCode.UnplannedAttributeQuery && warning.Method == name);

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
