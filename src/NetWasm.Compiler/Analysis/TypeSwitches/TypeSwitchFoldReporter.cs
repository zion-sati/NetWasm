// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.Extensions.Logging;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// Reports each closure build's type switch fold (event 4009) to the diagnostic log, and at Debug the types it folds and
// keeps.
internal sealed class TypeSwitchFoldReporter(ILogger<TypeSwitchFoldReporter> logger) : ITypeSwitchFoldObserver
{
    private static readonly Action<ILogger, int, int, int, int, int, int, Exception?> LogRound =
        LoggerMessage.Define<int, int, int, int, int, int>(
            LogLevel.Information,
            new EventId(4009, "TypeSwitchFold"),
            "Type switch fold {Round}: {Sites:N0} comparisons with typeof in {Methods:N0} methods, {Folded:N0} types " +
            "folded as never made, {Kept:N0} kept as made, {Rewritten:N0} bodies folded");

    private static readonly Action<ILogger, int, Exception?> LogScans =
        LoggerMessage.Define<int>(
            LogLevel.Information,
            new EventId(4009, "TypeSwitchFold"),
            "Type switch fold {Round}: the program scans the type table, so every type can be made");

    private static readonly Action<ILogger, int, string, string, Exception?> LogTypes =
        LoggerMessage.Define<int, string, string>(
            LogLevel.Debug,
            new EventId(4009, "TypeSwitchFold"),
            "Type switch fold {Round}: folded as never made: {Folded}; kept as made: {Kept}");

    private readonly ILogger<TypeSwitchFoldReporter> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public void Observe(TypeSwitchFoldRound round)
    {
        if (round.Scans) LogScans(_logger, round.Round, null);
        LogRound(_logger, round.Round, round.Sites, round.Methods, round.Folded, round.Kept, round.Rewritten, null);
        if (_logger.IsEnabled(LogLevel.Debug)) LogTypes(_logger, round.Round, Names(round.FoldedTypes), Names(round.KeptTypes), null);
    }

    private static string Names(ImmutableArray<string> types) =>
        types.IsEmpty ? "none" : string.Join(", ", types.Order(StringComparer.Ordinal));
}
