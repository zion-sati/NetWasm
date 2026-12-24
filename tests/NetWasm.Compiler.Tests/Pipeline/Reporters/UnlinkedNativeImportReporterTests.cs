// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Tests.Pipeline.Reporters;

public sealed class UnlinkedNativeImportReporterTests
{
    private static readonly ISymbolFormatter Symbols = new Names();

    // Two imports nothing links, and a method that imports nothing.
    private static ReachableProgram Marked() => ReportedPrograms.Of(
        ReportedPrograms.Method(2) with { UnboundNativeImport = Import("sound", "play") },
        ReportedPrograms.Method(1) with { UnboundNativeImport = Import("image", "decode") },
        ReportedPrograms.Method(0));

    [Fact]
    public void WarnsForEachImportNoLibraryProvidesInNameOrder()
    {
        var logger = new CompilerTestLogger<UnlinkedNativeImportReporter>();

        new UnlinkedNativeImportReporter(logger).Report(Marked(), Symbols);

        Assert.Equal(LogLevel.Warning, logger.Level);
        Assert.Collection(logger.Messages,
            message => Assert.StartsWith("Run1 imports 'decode' from native library 'image', which the application does " +
                "not link; calling it throws DllNotFoundException.", message),
            message => Assert.StartsWith("Run2 imports 'play' from native library 'sound', which the application does " +
                "not link; calling it throws DllNotFoundException.", message));
    }

    [Fact]
    public void ReportsNothingWithoutAWarningLogger() =>
        new UnlinkedNativeImportReporter(NullLogger<UnlinkedNativeImportReporter>.Instance).Report(Marked(), Symbols);

    [Fact]
    public void NeedsAProgramAndSymbols()
    {
        var reporter = new UnlinkedNativeImportReporter(new CompilerTestLogger<UnlinkedNativeImportReporter>());

        Assert.Throws<ArgumentNullException>(() => reporter.Report(null!, Symbols));
        Assert.Throws<ArgumentNullException>(() => reporter.Report(Marked(), null!));
    }

    private static NativeImportDeclaration Import(string library, string entryPoint) =>
        new(library, entryPoint, MethodImportAttributes.None, false, false, null);

    private sealed class Names : ISymbolFormatter
    {
        public string Format(EntityKey key) => throw new NotSupportedException();

        public string Format(MethodDefinitionModel method) => method.Name;
    }
}
