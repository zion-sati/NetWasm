// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;
using NetWasm.FastEdits.Edits;

namespace NetWasm.FastEdits.Tests.Edits;

public sealed class MemoryNotingReporterTests : IEditReporter, ILastMemoryWriter
{
    private readonly List<string> _did = [];

    Task IEditReporter.ReportAsync(EditResult result, int saves)
    {
        Assert.Equal(3, saves);
        _did.Add("report");
        return Task.CompletedTask;
    }

    void ILastMemoryWriter.Write(string notePath) => _did.Add(notePath);

    // The page comes first. What holds an edit up is no sign of what the next one needs.
    [Theory]
    [InlineData(nameof(EditOutcome.Placed), new[] { "report", "note" })]
    [InlineData(nameof(EditOutcome.Nothing), new[] { "report" })]
    [InlineData(nameof(EditOutcome.Held), new[] { "report" })]
    [InlineData(nameof(EditOutcome.Shown), new[] { "report" })]
    public async Task NotesItAfterAnEditThatThePageHas(string outcome, string[] did)
    {
        await new MemoryNotingReporter(this, this, "note").ReportAsync(new(null!, Enum.Parse<EditOutcome>(outcome), []), 3);

        Assert.Equal(did, _did);
    }

    [Fact]
    public async Task NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("reporter", () => new MemoryNotingReporter(null!, this, "note"));
        Assert.Throws<ArgumentNullException>("last", () => new MemoryNotingReporter(this, null!, "note"));
        Assert.Throws<ArgumentNullException>("notePath", () => new MemoryNotingReporter(this, this, null!));
        await Assert.ThrowsAsync<ArgumentNullException>("result", () => new MemoryNotingReporter(this, this, "note").ReportAsync(null!, 3));
    }
}
