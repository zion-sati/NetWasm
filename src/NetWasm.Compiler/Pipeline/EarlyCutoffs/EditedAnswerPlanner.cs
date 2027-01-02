// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EditedAnswerPlanner(ICalledMethodReader calls) : IEditedAnswerPlanner
{
    private readonly ICalledMethodReader _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public CutoffFinding<EditedAnswers> Plan(EditedMethodFacts facts, UnitProgramFacts program, ProgramMetadataServices metadata,
        EarlyCutoffStackTraces? stackTraces, EditedStaticData data, UnitAnswers last)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(last);
        var answers = new Dictionary<(UnitQueryKind Kind, string Key), object>();
        foreach (var method in facts.Analyzed.Methods)
        {
            foreach (var site in method.Instructions.CallSites)
            {
                answers[(UnitQueryKind.ManagedCallSite, $"{site.Key.Caller.CanonicalName}@{site.Key.InstructionOffset:x8}")] =
                    new UnitLookup<ManagedCallSite>(true, site);
            }
        }
        foreach (var (key, site) in facts.Analyzed.Sites.DispatchCallSites)
            answers[(UnitQueryKind.DispatchCallSite, key)] = new UnitLookup<DispatchCallSiteModel>(true, site);
        foreach (var (key, site) in facts.Analyzed.Sites.TypeTestSites)
            answers[(UnitQueryKind.TypeTestSite, key)] = new UnitLookup<TypeTestSiteModel>(true, site);
        // The last compile asked nothing of a method it did not have, or that nothing called where a reference was live. Only
        // a hot-reload build's analyses have items, and only such a build serves an edit that calls one: it may collect.
        foreach (var called in facts.Analyzed.Methods.Where(static method => !method.Items.IsEmpty)
            .SelectMany(method => _calls.Read(method, facts.Analyzed.Sites, metadata)))
        {
            // A call whose code is written in its place, as Unsafe.As, has no function. To say that it may collect costs a root at most.
            var name = called.Constructed?.CanonicalName ?? program.DirectMethods.GetValueOrDefault(called.Method.Key);
            var allocating = called.Constructed is null
                ? (UnitQueryKind.AllocatingMethod, Key: UnitQueryKeys.Of(called.Method.Key))
                : (UnitQueryKind.AllocatingConstructedMethod, Key: called.Constructed.CanonicalName);
            if (!last.Holds(allocating.Item1, allocating.Key)) answers[allocating] = true;
            if (name is not null && !last.Holds(UnitQueryKind.ByRefEffects, name))
                answers[(UnitQueryKind.ByRefEffects, name)] = new UnitLookup<ManagedByRefMethodEffects>(program.ByRefEffects.TryGetValue(name, out var assumed), assumed);
        }
        foreach (var (name, effects) in facts.ByRefEffects.ByMethod)
            answers[(UnitQueryKind.ByRefEffects, name)] = new UnitLookup<ManagedByRefMethodEffects>(true, effects);
        foreach (var (value, layout) in data.Strings) answers[(UnitQueryKind.StringLayout, value)] = layout;
        foreach (var (field, layout) in data.Fields) answers[field] = layout;
        foreach (var (type, layout) in data.ConstantTypes) answers[(UnitQueryKind.ValueLayout, type)] = layout;
        foreach (var (type, address) in data.TypeObjects) answers[(UnitQueryKind.TypeObjectAddress, type)] = new UnitLookup<ProgramNumber>(true, address);
        foreach (var (method, locations) in stackTraces?.EditedLocations ?? [])
            answers[(UnitQueryKind.StackTraceLocationSymbols, UnitTargetKeys.TracedMethod(method))] = locations;
        foreach (var (method, id) in stackTraces?.AppendedMethods ?? [])
        {
            answers[method.Constructed is { } instance
                ? (UnitQueryKind.StackTraceConstructedMethodId, instance)
                : (UnitQueryKind.StackTraceDirectMethodId, UnitQueryKeys.Of(method.Definition))] = new UnitLookup<int>(id is not null, id ?? 0);
        }
        // A program without stack traces shows no method, whichever the last compile asked of.
        if (stackTraces is null)
        {
            foreach (var method in facts.Analyzed.Methods.Select(static method => method.Method))
            {
                answers[method.IsConstructed
                    ? (UnitQueryKind.StackTraceConstructedMethodId, method.CanonicalName)
                    : (UnitQueryKind.StackTraceDirectMethodId, UnitQueryKeys.Of(method.Definition.Key))] = new UnitLookup<int>(false, 0);
            }
        }
        // A call dispatched by flow takes the last compile's site, its targets the flow's, at the call's offset now.
        foreach (var (planned, kept) in facts.FlowCalls.Calls)
        {
            var site = last.Get<UnitLookup<DispatchCallSiteModel>>(UnitQueryKind.DispatchCallSite, kept);
            if (!site.Found) return CutoffFinding<EditedAnswers>.Blocked($"the last compile has no call at {kept}");
            answers[(UnitQueryKind.DispatchCallSite, planned.Key)] =
                new UnitLookup<DispatchCallSiteModel>(true, site.Value! with { IlOffset = planned.IlOffset });
        }
        return new EditedAnswers(answers);
    }
}
