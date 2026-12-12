// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NetWasm.Compiler.Analysis.TypeSwitches;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

public sealed class TypeSwitchFoldReporterTests
{
    [Fact]
    public void ReportsEachRoundAndATableScan()
    {
        var logger = new CompilerTestLogger<TypeSwitchFoldReporter>();
        var reporter = new TypeSwitchFoldReporter(logger);

        reporter.Observe(new(2, 1234, 7, 3, 4, false, 5));
        reporter.Observe(new(3, 0, 0, 0, 0, true, 0));

        Assert.Equal(
        [
            "Type switch fold 2: 1,234 comparisons with typeof in 7 methods, 3 types folded as never made, 4 kept as made, 5 bodies folded",
            "Type switch fold 2: folded as never made: none; kept as made: none",
            "Type switch fold 3: the program scans the type table, so every type can be made",
            "Type switch fold 3: 0 comparisons with typeof in 0 methods, 0 types folded as never made, 0 kept as made, 0 bodies folded",
            "Type switch fold 3: folded as never made: none; kept as made: none",
        ], logger.Messages);
    }

    [Fact]
    public void ReportsTheTypesAtDebugOnly()
    {
        var logger = new CompilerTestLogger<TypeSwitchFoldReporter>();
        var round = new TypeSwitchFoldRound(4, 2, 1, 2, 0, false, 1) { FoldedTypes = ["Fixture.B", "Fixture.A"] };
        new TypeSwitchFoldReporter(logger).Observe(round);
        new TypeSwitchFoldReporter(NullLogger<TypeSwitchFoldReporter>.Instance).Observe(round);

        Assert.Equal(LogLevel.Debug, logger.Level);
        Assert.Equal("Type switch fold 4: folded as never made: Fixture.A, Fixture.B; kept as made: none", logger.Messages[^1]);
        Assert.Equal(2, logger.Messages.Count);
    }

    [Fact]
    public void RejectsAMissingLogger() =>
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchFoldReporter(null!));
}
