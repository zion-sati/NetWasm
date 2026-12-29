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

// A type that an edit adds answers virtual calls. All of the edit's methods are analyzed again then, for their own calls may reach it
// too, together with the code of the program that needs a case for it. An edit that only names the type counts as one that makes an
// object of it, for the program has the type from then on, and a later edit that makes one adds nothing.
internal sealed class NewReceiverRoundRunner(IEditRoundRunner rounds, IAddedTypeReader types, IConcernedCodeFinder concerned, IAppendableMethodClassifier appendable) : IEditRoundRunner
{
    private readonly IEditRoundRunner _rounds = rounds ?? throw new ArgumentNullException(nameof(rounds));
    private readonly IAddedTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IConcernedCodeFinder _concerned = concerned ?? throw new ArgumentNullException(nameof(concerned));
    private readonly IAppendableMethodClassifier _appendable = appendable ?? throw new ArgumentNullException(nameof(appendable));

    public CutoffFinding<EditRounds> Run(ImmutableArray<WrittenMethod> first, EditedProgram program, EditedMethodAnalysis analysis, EarlyCutoffRequest request,
        KeptCompilation kept, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(metadata);
        var receivers = program.AllocatedTypes;
        ImmutableArray<EntityKey> known = [];
        var written = first.ToDictionary(static method => method.Key);
        var added = new Dictionary<CompiledMethodKey, WrittenMethod>();
        ImmutableArray<AnsweredDeclaration> declarations = [];
        ImmutableArray<UnitTypeCases> cases = [.. kept.Plans.Program.TypeCases, .. kept.Facts.PatchLedger?.TypeCases ?? []];
        while (true)
        {
            if (!_rounds.Run([.. written.Values], program with { AllocatedTypes = receivers }, analysis, request, kept, metadata).Holds(out var ran, out var stuck)) return Blocked(stuck);
            foreach (var method in ran.Added) added.TryAdd(method.Key, method);
            // Only a hot-reload build's program takes types.
            var types = kept.Facts.PatchLedger is null ? [] : _types.Read(ran.Rounds.SelectMany(static round => round.Methods), kept.Plans.Numbers, request.Metadata, metadata);
            if (types.Length == known.Length) return new EditRounds(ran.Rounds, [.. added.Values]) { Declarations = declarations };
            known = types;
            if (!_concerned.Find(cases, types, analysis.Answers, request, metadata).Holds(out var code, out var unread)) return Blocked(unread);
            // Another collection, for what is found of one is kept as long as it is passed (ISlotTargetFinder).
            receivers = [.. receivers.Union(code.Receivers)];
            foreach (var method in code.Methods.Concat(ran.Added)) written.TryAdd(method.Key, method);
            foreach (var target in code.Answers.SelectMany(static answer => answer.Targets).Select(static target => target.Method)
                .Where(method => !kept.Plans.Program.Has(method.Definition.Key, method.IsConstructed ? method : null)))
            {
                var answer = new WrittenMethod(target.Definition.Key, target.IsConstructed ? target : null);
                if (written.ContainsKey(answer.Key)) continue;
                if (!_appendable.IsAppendable(target.Definition, answer.Constructed, metadata)) return Blocked($"{target.CanonicalName} answers a virtual call and has no function of its own");
                written.Add(answer.Key, answer);
                added.Add(answer.Key, answer);
            }
            declarations = analysis.Answers.Find([.. code.Shared], receivers);
        }
    }

    private static CutoffFinding<EditRounds> Blocked(string obstacle) => CutoffFinding<EditRounds>.Blocked(obstacle);
}
