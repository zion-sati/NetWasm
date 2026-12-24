// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.ExceptionServices;
using Microsoft.Extensions.Logging;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.Batches;

namespace NetWasm.Compiler.Wasm.Tests.Batches;

public sealed class BodyWindowCompleterTests
{
    private readonly Recorder _recorder = new();

    [Fact]
    public void LogsAreReplayedInOrderBeforeTheLayoutsArePublished()
    {
        var window = Window(3);

        Assert.Same(window.Results, new BodyWindowCompleter(_recorder).Complete(window));

        Assert.Equal(["body 10", "body 11", "body 12", "publish"], _recorder.Events);
    }

    [Fact]
    public void TheFirstFailureIsThrownAfterTheLogsUpToItAndNothingIsPublished()
    {
        var window = Window(4);
        window.Failures[1] = ExceptionDispatchInfo.Capture(new InvalidOperationException("first"));
        window.Failures[2] = ExceptionDispatchInfo.Capture(new InvalidOperationException("second"));

        var failure = Assert.Throws<InvalidOperationException>(() => new BodyWindowCompleter(_recorder).Complete(window));

        Assert.Equal("first", failure.Message);
        Assert.Equal(["body 10", "body 11"], _recorder.Events);
    }

    [Fact]
    public void AWindowIsRequired() => Assert.Throws<ArgumentNullException>("window", () =>
        new BodyWindowCompleter(_recorder).Complete(null!));

    // Two workers emitted the window's bodies in turn, each logging its index.
    private EmittedWindow Window(int count)
    {
        var workers = new[] { BatchFixtures.Worker(logger: _recorder), BatchFixtures.Worker(logger: _recorder) };
        var window = new EmittedWindow(10, count);
        for (var index = count - 1; index >= 0; index--)
        {
            var worker = window.Owners[index] = workers[index % 2];
            worker.Logger.BeginMethod(10 + index);
            worker.Logger.Log(LogLevel.Information, default, index, null, (state, _) => $"body {10 + state}");
            worker.Logger.EndMethod();
        }
        return window;
    }

    private sealed class Recorder : ILogger<WasmModuleEmitterFactory>, IManagedLayoutForkPublisher
    {
        public List<string> Events { get; } = [];

        public void Publish() => Events.Add("publish");

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Events.Add(formatter(state, exception));
    }
}
