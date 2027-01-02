// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface ILoopReadEffectSummarizer
{
    // What the loop's instructions may change before a later read in the loop.
    LoopReadEffects Summarize(ReadHoistingMethod method, RoslynLoop loop);
}

// An instruction every path from which leaves the loop changes nothing the loop reads again, such as the constructor of
// the exception a guard throws. A run an enclosing loop moved only reads, and the statics it reads are of types that
// loop's facts hold initialized. The slots something takes the address of count as written.
internal sealed class LoopReadEffectSummarizer(ILoopExitFinder exits) : ILoopReadEffectSummarizer
{
    private readonly ILoopExitFinder _exits = exits ?? throw new ArgumentNullException(nameof(exits));

    public LoopReadEffects Summarize(ReadHoistingMethod method, RoslynLoop loop)
    {
        ArgumentNullException.ThrowIfNull(method);
        var effects = new LoopReadEffects();
        effects.WrittenSlots.UnionWith(method.Exposed);
        var exits = _exits.Find(method.Layout, loop);
        for (var index = loop.Jump + 1; index <= loop.End; index++)
        {
            if (exits[index - loop.Jump - 1]) continue;
            var effect = method.Effects.Of(index);
            if (effect.Overwrites is { } overwrite) Add(effects.Overwrites, overwrite);
            effects.ChangesReferenceElements |= effect.ChangesReferenceElements;
            switch (effect)
            {
                case FieldLoadEffect.Everything:
                    effects.ChangesEveryField = true;
                    break;
                case FieldLoadEffect.FieldStore store:
                    effects.StoredFields.Add(store.Definition);
                    break;
                case FieldLoadEffect.SlotStore store:
                    effects.WrittenSlots.Add(store.Slot);
                    break;
                case FieldLoadEffect.StaticAccess access:
                    if (access.RunsInitializer) effects.StaticTypes.Add(access.DeclaringType);
                    if (access.Stored is { } stored) effects.StoredFields.Add(stored);
                    break;
            }
        }
        return effects;
    }

    // Overwrites of one kind that spare different fields spare none together.
    private static void Add(Dictionary<(FieldContainer From, FieldStorage Stored), FieldOverwrite> overwrites, FieldOverwrite overwrite)
    {
        var kind = (overwrite.From, overwrite.Stored);
        overwrites[kind] = overwrites.TryGetValue(kind, out var earlier) && earlier.Spared != overwrite.Spared
            ? overwrite with { Spared = null }
            : overwrite;
    }
}
