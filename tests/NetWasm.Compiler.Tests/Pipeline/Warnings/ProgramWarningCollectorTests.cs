// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.Warnings;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.Warnings;

public sealed class ProgramWarningCollectorTests
{
    private static readonly ReachableProgram Program = ValidationTestData.Program();
    private static readonly ISymbolFormatter Symbols = ValidationTestData.Symbols();
    private static readonly CompilationPreparation Preparation = EditedMethodFixtures.Preparation();

    [Fact]
    public void EveryFinderIsAskedInItsPlace()
    {
        var collector = new ProgramWarningCollector([new Finder("A", "B"), new Finder(), new Finder("C")]);

        Assert.Equal(["A", "B", "C"], collector.Collect(Program, Symbols, Preparation).Select(static warning => warning.Text));
    }

    [Fact]
    public void NeedsItsFindersAndAWholeRequest()
    {
        var collector = new ProgramWarningCollector([]);

        Assert.Throws<ArgumentNullException>("finders", static () => new ProgramWarningCollector(null!));
        Assert.Throws<ArgumentNullException>("program", () => collector.Collect(null!, Symbols, Preparation));
        Assert.Throws<ArgumentNullException>("symbols", () => collector.Collect(Program, null!, Preparation));
        Assert.Throws<ArgumentNullException>("preparation", () => collector.Collect(Program, Symbols, null!));
    }

    private sealed class Finder(params string[] texts) : IProgramWarningFinder
    {
        public IEnumerable<ProgramWarning> Find(ReachableProgram program, ISymbolFormatter symbols, CompilationPreparation preparation)
        {
            Assert.Same(Program, program);
            Assert.Same(Symbols, symbols);
            Assert.Same(Preparation, preparation);
            return texts.Select(static text => new ProgramWarning(DiagnosticCode.MissingApi, "Unit.M()", text));
        }
    }
}
