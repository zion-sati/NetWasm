// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.Batches;

namespace NetWasm.Compiler.Wasm.Tests.Batches;

public sealed class BodyWindowRunnerTests
{
    private readonly List<string> _events = [];

    // A window is completed before the next is emitted, and consumed beside the next's emission; the last is consumed
    // alone. Each window is prepared once, before any of its bodies is consumed.
    [Fact]
    public void EachWindowIsConsumedInOrderBesideTheNextsEmission()
    {
        var count = 2 * EmittedWindow.Capacity + 3;
        var consumed = new List<int>();

        Runner().Run(count, static (_, _) => null!, (index, _) => consumed.Add(index),
            (start, results) => _events.Add($"prepare {start} {results.Count} after {consumed.Count}"));

        Assert.Equal(Enumerable.Range(0, count), consumed);
        Assert.Equal([
            "emit 0 4096", "complete 0",
            "emit 4096 4096", "beside", "prepare 0 4096 after 0", "complete 4096",
            "emit 8192 3", "beside", "prepare 4096 4096 after 4096", "complete 8192",
            "prepare 8192 3 after 8192"], _events);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(EmittedWindow.Capacity)]
    public void ASetThatFitsAWindowIsConsumedAfterIt(int count)
    {
        var consumed = 0;

        Runner().Run(count, static (_, _) => null!, (_, _) => consumed++, prepare: null);

        Assert.Equal(count, consumed);
        Assert.Equal([$"emit 0 {count}", "complete 0"], _events);
    }

    [Fact]
    public void AnEmptySetEmitsAndConsumesNothing()
    {
        Runner().Run(0, static (_, _) => null!, static (_, _) => throw new NotSupportedException(),
            static (_, _) => throw new NotSupportedException());

        Assert.Empty(_events);
    }

    [Fact]
    public void AConsumerIsRequired() => Assert.Throws<ArgumentNullException>("consume", () =>
        Runner().Run(0, static (_, _) => null!, null!, null));

    private BodyWindowRunner Runner()
    {
        var windows = new Windows(_events);
        return new(windows, windows);
    }

    private sealed class Windows(List<string> events) : IBodyWindowEmitter, IBodyWindowCompleter
    {
        public void Emit(EmittedWindow window, Func<ManagedBodyWorker, int, ManagedBodyEmission> emit, Action? alongside)
        {
            events.Add($"emit {window.Start} {window.Count}");
            if (alongside is null) return;
            events.Add("beside");
            alongside();
        }

        public ManagedBodyEmission[] Complete(EmittedWindow window)
        {
            events.Add($"complete {window.Start}");
            return window.Results;
        }
    }
}
