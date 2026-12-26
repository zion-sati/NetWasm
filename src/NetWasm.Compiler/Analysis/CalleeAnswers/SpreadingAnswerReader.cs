// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.CalleeAnswers;

// Asks each question once a compile. A yes goes from each question that has it by itself to those that passed on to it, so
// the answers are the same whichever is asked first, also of methods that call one another.
internal sealed class SpreadingAnswerReader<TQuestion>(IOwnAnswerReader<TQuestion> own) : ISpreadingAnswerReader<TQuestion>
    where TQuestion : IEquatable<TQuestion>
{
    private readonly IOwnAnswerReader<TQuestion> _own = own ?? throw new ArgumentNullException(nameof(own));
    private readonly ConcurrentDictionary<TQuestion, bool> _answers = new();

    public bool Read(TQuestion question)
    {
        if (_answers.TryGetValue(question, out var known)) return known;
        var affirmed = new HashSet<TQuestion>();
        var askers = new Dictionary<TQuestion, List<TQuestion>>();
        var read = new HashSet<TQuestion>();
        var unread = new Stack<TQuestion>([question]);
        while (unread.TryPop(out var next))
        {
            if (!read.Add(next)) continue;
            if (_answers.TryGetValue(next, out var answered))
            {
                if (answered) affirmed.Add(next);
                continue;
            }
            if (_own.Read(next) is not { } passed)
            {
                affirmed.Add(next);
                continue;
            }
            foreach (var target in passed)
            {
                if (!askers.TryGetValue(target, out var asking)) askers.Add(target, asking = []);
                asking.Add(next);
                unread.Push(target);
            }
        }
        Spread(affirmed, askers);
        foreach (var answered in read) _answers.TryAdd(answered, affirmed.Contains(answered));
        return affirmed.Contains(question);
    }

    private static void Spread(HashSet<TQuestion> affirmed, Dictionary<TQuestion, List<TQuestion>> askers)
    {
        var pending = new Stack<TQuestion>(affirmed);
        while (pending.TryPop(out var next))
        {
            foreach (var asker in askers.GetValueOrDefault(next, []))
            {
                if (affirmed.Add(asker)) pending.Push(asker);
            }
        }
    }
}
