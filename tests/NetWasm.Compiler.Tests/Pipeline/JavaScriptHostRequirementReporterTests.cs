// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using Microsoft.Extensions.Logging;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Tests.Pipeline;

// Where no JavaScript host runs the program, each reached method that needs one warns NW1023 once, in name order,
// whether the program reaches it as a definition, as a constructed instance or both; the as-error switch fails naming
// every one. With a JavaScript host, or nothing to report, or no one listening for warnings, nothing happens.
public sealed class JavaScriptHostRequirementReporterTests
{
    private static readonly AssemblyIdentity Assembly = new("Interop");

    [Fact]
    public void EachReachedMethodWarnsOnceInNameOrder()
    {
        var logger = new Logger(enabled: true);

        new JavaScriptHostRequirementReporter(logger).Report(Program(), new Symbols(), javaScriptHost: false,
            asError: false);

        Assert.Equal(["Lib.Global", "Lib.Log"], logger.Entries.Select(static entry => entry.Message[..entry.Message.IndexOf(' ')]));
        Assert.All(logger.Entries, static entry =>
        {
            Assert.Equal(LogLevel.Warning, entry.Level);
            Assert.Equal("NW1023", entry.Id.Name);
            Assert.Equal((int)DiagnosticCode.JavaScriptInteropWithoutHost, entry.Id.Id);
            Assert.Contains("throws PlatformNotSupportedException", entry.Message, StringComparison.Ordinal);
            Assert.Contains("NetWasmRawWasm=true", entry.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void TheAsErrorSwitchFailsNamingEveryMethod()
    {
        var logger = new Logger(enabled: false);

        var error = Assert.Throws<CompilerException>(() => new JavaScriptHostRequirementReporter(logger)
            .Report(Program(), new Symbols(), javaScriptHost: false, asError: true));

        Assert.Equal(DiagnosticCode.JavaScriptInteropWithoutHost, error.Diagnostic.Code);
        Assert.Equal("Lib.Global", error.Diagnostic.Method);
        Assert.Contains("Lib.Global, Lib.Log.", error.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("NetWasmRawWasm=true", error.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Empty(logger.Entries);
    }

    [Theory]
    [InlineData(true, true, true, true)]
    [InlineData(false, false, false, true)]
    [InlineData(false, true, false, false)]
    [InlineData(false, true, true, false)]
    public void NothingHappensWithAHostNothingToReportOrNoListener(bool javaScriptHost, bool enabled, bool asError,
        bool required)
    {
        var logger = new Logger(enabled);

        new JavaScriptHostRequirementReporter(logger).Report(Program(required), new Symbols(), javaScriptHost, asError);

        Assert.Empty(logger.Entries);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var reporter = new JavaScriptHostRequirementReporter(new Logger(enabled: true));

        Assert.Throws<ArgumentNullException>("program", () => reporter.Report(null!, new Symbols(), false, false));
        Assert.Throws<ArgumentNullException>("symbols", () => reporter.Report(Program(), null!, false, false));
    }

    // Log and Global need a JavaScript host (when required); Plain does not. Global is also a constructed instance.
    private static ReachableProgram Program(bool required = true)
    {
        ManagedMethodBody Body(int token, string name, bool needsHost) => ValidationTestData.ManagedMethodBody(
            [new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())],
            new MethodDefinitionModel(new EntityKey(Assembly, token), new EntityKey(Assembly, 0x02000001), name, true,
                MethodSignatureModel.Create(CliValueKind.Void), 1)
            { RequiresJavaScriptHost = needsHost && required });

        var log = Body(0x06000001, "Log", needsHost: true);
        var plain = Body(0x06000002, "Plain", needsHost: false);
        var global = Body(0x06000003, "Global", needsHost: true);
        return new ReachableProgram(null,
            ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty
                .Add(log.Method.Definition.Key, log)
                .Add(plain.Method.Definition.Key, plain)
                .Add(global.Method.Definition.Key, global).ToProgramDictionary(),
            [], [], [], [], [], [], [], [], [])
        {
            ConstructedMethods = ImmutableDictionary<string, ManagedMethodBody>.Empty.WithComparers(StringComparer.Ordinal)
                .Add(global.Method.CanonicalName, global).ToProgramDictionary(),
        };
    }

    private sealed class Symbols : ISymbolFormatter
    {
        public string Format(EntityKey key) => key.ToString();

        public string Format(MethodDefinitionModel method) => $"Lib.{method.Name}";
    }

    private sealed class Logger(bool enabled) : ILogger<JavaScriptHostRequirementReporter>
    {
        public List<(LogLevel Level, EventId Id, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => enabled;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Entries.Add((logLevel, eventId, formatter(state, exception)));
    }
}
