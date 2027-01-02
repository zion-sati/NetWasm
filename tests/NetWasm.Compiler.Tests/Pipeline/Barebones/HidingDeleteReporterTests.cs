// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Assemblies.Methods;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Extensions.Logging;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class HidingDeleteReporterTests
{
    private static readonly AssemblyIdentity Program = new("Program");
    private static readonly EntityKey Class = new(Program, 0x02000002);
    private static readonly EntityKey Struct = new(Program, 0x02000003);

    [Fact]
    public void EachDeleteThatACallWithoutArgumentsFitsWarns()
    {
        var logger = new Logger(enabled: true);

        var arguments = new AllButTheThird();

        new HidingDeleteReporter(logger, arguments).Report(Metadata(
            Method(2, Class),
            Method(1, Class),
            Method(3, Class),
            Method(4, Class) with { GenericArity = 1 },
            Method(5, Class) with { IsStatic = true },
            Method(6, Struct),
            Method(7, Class) with { Name = "Remove" }), new Symbols());

        // The parameters of every other method stay unread.
        Assert.Equal([2, 1, 3], arguments.Asked);
        Assert.Equal(["Method1", "Method2"], logger.Entries.Select(static entry => entry.Message.Split(' ')[0]));
        Assert.All(logger.Entries, static entry =>
        {
            Assert.Equal("NW1033", entry.Id.Name);
            Assert.Equal((int)DiagnosticCode.HidingDelete, entry.Id.Id);
            Assert.Contains("Memory.Delete(value)", entry.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void NothingIsLookedForWithoutAListener()
    {
        var logger = new Logger(enabled: false);
        var arguments = new AllButTheThird();

        new HidingDeleteReporter(logger, arguments).Report(Metadata(Method(1, Class)), new Symbols());

        Assert.Empty(logger.Entries);
        Assert.Empty(arguments.Asked);
    }

    [Fact]
    public void NeedsItsParts()
    {
        var reporter = new HidingDeleteReporter(new Logger(enabled: true), new AllButTheThird());

        Assert.Throws<ArgumentNullException>("logger", () => new HidingDeleteReporter(null!, new AllButTheThird()));
        Assert.Throws<ArgumentNullException>("arguments", () => new HidingDeleteReporter(new Logger(enabled: true), null!));
        Assert.Throws<ArgumentNullException>("metadata", () => reporter.Report(null!, new Symbols()));
        Assert.Throws<ArgumentNullException>("symbols", () => reporter.Report(Metadata(), null!));
    }

    private static MethodDefinitionModel Method(int row, EntityKey type) =>
        new(new EntityKey(Program, 0x06000000 + row), type, "Delete", false, MethodSignatureModel.Create(CliValueKind.Void), 1);

    private static MetadataCompilationSnapshot Metadata(params MethodDefinitionModel[] methods) =>
        new([], Program, [Type(Class, false), Type(Struct, true)], [.. methods], [], ImmutableDictionary<string, string>.Empty);

    private static TypeDefinitionModel Type(EntityKey key, bool isValueType) => new(key, "", key.ToString(), isValueType, [], []);

    private sealed class AllButTheThird : IOptionalArgumentReader
    {
        public List<int> Asked { get; } = [];

        public bool Read(MetadataCompilationSnapshot metadata, MethodDefinitionModel method)
        {
            Asked.Add(method.Key.MetadataToken & 0xff);
            return Asked[^1] != 3;
        }
    }

    private sealed class Symbols : ISymbolFormatter
    {
        public string Format(EntityKey key) => key.ToString();

        public string Format(MethodDefinitionModel method) => $"Method{method.Key.MetadataToken & 0xff}";
    }

    private sealed class Logger(bool enabled) : ILogger<HidingDeleteReporter>
    {
        public List<(EventId Id, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => enabled;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Entries.Add((eventId, formatter(state, exception)));
    }
}
