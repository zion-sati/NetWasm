// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Globalization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EditedAnswerPlanner : IEditedAnswerPlanner
{
    public CutoffFinding<EditedAnswers> Plan(EditedMethodFacts facts, EarlyCutoffStackTraces? stackTraces, EditedStrings strings,
        UnitAnswers last)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(strings);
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
        foreach (var (name, effects) in facts.ByRefEffects.ByMethod)
            answers[(UnitQueryKind.ByRefEffects, name)] = new UnitLookup<ManagedByRefMethodEffects>(true, effects);
        foreach (var (value, layout) in strings.Layouts) answers[(UnitQueryKind.StringLayout, value)] = layout;
        foreach (var (id, locations) in stackTraces?.EditedLocations ?? [])
            answers[(UnitQueryKind.StackTraceLocationSymbols, id.ToString(CultureInfo.InvariantCulture))] = locations;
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
