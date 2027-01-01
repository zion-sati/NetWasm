// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// A type that an edit adds answers virtual calls, and so does an override. All of the edit's methods are analyzed again then, for
// their own calls may reach it too, together with the code of the program that needs a case for it. An edit that only names the type
// counts as one that makes an object of it, for the program has the type from then on, and a later edit that makes one adds nothing.
internal sealed class NewReceiverRoundRunner(IEditRoundRunner rounds, IAddedTypeReader types, IFirstMadeTypeReader made, IChangedOverrideReader overrides, IConcernedCodeFinder concerned,
    IAnsweringMethodFinder answering, IMemberExecutionObstacleFinder members) : IEditRoundRunner
{
    private readonly IEditRoundRunner _rounds = rounds ?? throw new ArgumentNullException(nameof(rounds));
    private readonly IAddedTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IFirstMadeTypeReader _made = made ?? throw new ArgumentNullException(nameof(made));
    private readonly IChangedOverrideReader _overrides = overrides ?? throw new ArgumentNullException(nameof(overrides));
    private readonly IConcernedCodeFinder _concerned = concerned ?? throw new ArgumentNullException(nameof(concerned));
    private readonly IAnsweringMethodFinder _answering = answering ?? throw new ArgumentNullException(nameof(answering));
    private readonly IMemberExecutionObstacleFinder _members = members ?? throw new ArgumentNullException(nameof(members));

    public CutoffFinding<EditRounds> Run(ImmutableArray<WrittenMethod> first, EditedProgram program, EditedMethodAnalysis analysis, EarlyCutoffRequest request,
        KeptCompilation kept, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(metadata);
        // Only a hot-reload build's program takes types and overrides, and what they call.
        var takesEdits = kept.Facts.PatchLedger is not null;
        var changed = ChangedOverrides.None;
        if (takesEdits && !_overrides.Read(program, request, kept, metadata).Holds(out changed, out var direct)) return Blocked(direct);
        var receivers = program.AllocatedTypes;
        ImmutableArray<CliTypeIdentity> known = [];
        var isComplete = changed.Receivers.IsEmpty;
        var written = first.ToDictionary(static method => method.Key);
        var added = new Dictionary<CompiledMethodKey, WrittenMethod>();
        ImmutableArray<AnsweredDeclaration> declarations = [], answers = [];
        ImmutableArray<UnitTypeCases> cases = [.. kept.Plans.Program.TypeCases, .. kept.Facts.PatchLedger?.TypeCases ?? []];
        while (true)
        {
            if (!_rounds.Run([.. written.Values], program with { AllocatedTypes = receivers }, analysis, request, kept, metadata).Holds(out var ran, out var stuck)) return Blocked(stuck);
            foreach (var method in ran.Added) added.TryAdd(method.Key, method);
            if (!takesEdits) return new EditRounds(ran.Rounds, [.. added.Values]);
            var methods = ran.Rounds.SelectMany(static round => round.Methods).ToArray();
            // No code has a case for a type that nothing made an object of, whichever compile gave it its number.
            ImmutableArray<CliTypeIdentity> types = [.. _types.Read(methods, kept.Plans.Numbers, request, metadata), .. _made.Read(methods, kept.Plans, request, metadata)];
            var grew = !isComplete || types.Length != known.Length;
            if (grew)
            {
                (known, isComplete) = (types, true);
                if (!_concerned.Find(cases, types, changed, analysis.Answers, request, metadata).Holds(out var code, out var unread)) return Blocked(unread);
                if (_members.Find(kept.Plans, code.Receivers, changed, analysis.Answers, metadata) is { } listed) return Blocked(listed);
                // Another collection, for what is found of one is kept as long as it is passed (ISlotTargetFinder).
                receivers = [.. receivers.Union(code.Receivers)];
                foreach (var method in code.Methods) written.TryAdd(method.Key, method);
                answers = code.Answers;
                declarations = analysis.Answers.Find([.. code.Shared], receivers);
            }
            foreach (var method in ran.Added) written.TryAdd(method.Key, method);
            if (!_answering.Find(ran.Rounds, answers, written.Keys.ToHashSet(), request, kept, metadata).Holds(out var needed, out var unanswered)) return Blocked(unanswered);
            foreach (var method in needed)
            {
                written.Add(method.Key, method);
                added.Add(method.Key, method);
            }

            if (!grew && needed.Count == 0) return new EditRounds(ran.Rounds, [.. added.Values]) { Declarations = declarations };
        }
    }

    private static CutoffFinding<EditRounds> Blocked(string obstacle) => CutoffFinding<EditRounds>.Blocked(obstacle);
}
