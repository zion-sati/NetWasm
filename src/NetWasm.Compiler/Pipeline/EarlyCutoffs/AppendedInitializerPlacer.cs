// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class AppendedInitializerPlacer(IAppendedInitializerJoiner joiner) : IAppendedInitializerPlacer
{
    private readonly IAppendedInitializerJoiner _joiner = joiner ?? throw new ArgumentNullException(nameof(joiner));

    public CutoffFinding<KeptCompilation> Place(KeptCompilation kept, WrittenMethods written, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(metadata);
        // Only an edit of a hot-reload build adds a method, and a generic type's constructor is an instantiation's.
        if (kept.Facts.PatchLedger is not { } ledger) return kept;
        var known = ledger.Initializers.Select(static initializer => initializer.Constructor.Definition).ToHashSet();
        var constructors = written.Appended.Values.Where(static method => method.Constructed is null).Select(static method => method.Definition)
            .Where(method => metadata.Methods.GetMethod(method).Name == ".cctor" && !known.Contains(method)).OrderBy(static method => method.MetadataToken).ToArray();
        if (constructors.Length == 0) return kept;
        // Its functions share the one that keeps what a constructor threw.
        if (kept.Plans.Target.ModuleData.StaticInitializerFunctions is null) return Blocked("the program has no static constructor, and the edit adds the first one");
        var (first, next) = (ManagedTypeLayoutCompiler.Align(ledger.NextAddress, sizeof(int)), ledger.NextFunction + constructors.Length);
        var end = first + constructors.Length * sizeof(int);
        if (end > ledger.EndAddress) return Blocked("the room for the static data of edits is full");
        if (next > ledger.EndFunction) return Blocked("the room for the functions of edits is full");
        var functions = kept.Plans.Target.FunctionIndices.DirectMethods;
        // The room is zero: no constructor has run.
        var added = constructors.Select((constructor, position) => new AppendedInitializer(new(constructor), functions[constructor].Value,
            ledger.NextFunction + position, first + position * sizeof(int))).ToArray();
        var plans = _joiner.Join(kept.Plans, [.. added]);
        return kept with
        {
            Facts = kept.Facts with
            {
                SlottedFunctions = [.. kept.Facts.SlottedFunctions, .. added.Select(static initializer => initializer.Function)],
                PatchLedger = ledger with { NextAddress = end, NextFunction = next, Initializers = [.. ledger.Initializers, .. added] },
            },
            Plans = plans,
            Units = new(kept.Units.Loaded, new(() => kept.Units.Answers.With(plans.Layouts))),
        };
    }

    private static CutoffFinding<KeptCompilation> Blocked(string obstacle) => CutoffFinding<KeptCompilation>.Blocked(obstacle);
}
