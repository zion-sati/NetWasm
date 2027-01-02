// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Text;
using System.Text.Json;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.FastEdits.Builds;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.Hosting;
using NetWasm.TestInfrastructure;

namespace NetWasm.FastEdits.Tests.Builds;

public sealed class EditProcessEnderTests : IOwnFileReader, IRunningProcessReader, IProcessEnder, IProcessExitWaiter
{
    private static readonly RunningProcess Noted = new(7, new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc), "/usr/bin/dotnet");

    private readonly List<string> _did = [];
    private string? _note = JsonSerializer.Serialize(Noted, SessionNoteJsonContext.Default.RunningProcess);
    private RunningProcess? _running = Noted;

    OwnFile? IOwnFileReader.Read(string path, int longest)
    {
        Assert.Equal((Path.Combine("edits", "edit-process.json"), 64 << 10), (path, longest));
        return _note is null ? null : new([.. Encoding.UTF8.GetBytes(_note)], default);
    }

    RunningProcess? IRunningProcessReader.Read(int id) => id == 7 ? _running : null;

    void IProcessEnder.End(RunningProcess process) => _did.Add($"end {process.Id}");

    bool IProcessExitWaiter.Wait(RunningProcess process, TimeSpan limit)
    {
        _did.Add($"wait {process.Id} {limit.TotalSeconds}");
        return false;
    }

    private List<string> End()
    {
        new EditProcessEnder(this, this, this, this).End("edits");
        return _did;
    }

    [Fact]
    public void EndsTheOneThatTheNoteNames() => Assert.Equal(["end 7", "wait 7 5"], End());

    [Fact]
    public void LeavesAnotherWithItsNumberAlone()
    {
        _running = Noted with { Started = Noted.Started!.Value.AddMinutes(1) };

        Assert.Empty(End());
    }

    [Fact]
    public void AnEndedOneIsFine()
    {
        _running = null;

        Assert.Empty(End());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{")]
    public void WithoutANoteNothingIsEnded(string? note)
    {
        _note = note;

        Assert.Empty(End());
    }

    [Fact]
    public void NeedsAFolder() => Assert.Throws<ArgumentException>("folder", () => new EditProcessEnder(this, this, this, this).End(""));

    // The nwc of an edit is a child of the process.
    [Fact]
    public async Task WhatItStartedEndsToo()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "It starts a shell.");
        using var parent = Process.Start(new ProcessStartInfo("/bin/sh", ["-c", "sleep 300 & echo $!; wait"]) { RedirectStandardOutput = true })!;
        var child = int.Parse((await parent.StandardOutput.ReadLineAsync(TestContext.Current.CancellationToken))!, System.Globalization.CultureInfo.InvariantCulture);
        var processes = RunningProcesses.Reader;
        var started = processes.Read(child)!;

        new ProcessEnder(processes, withChildren: true).End(processes.Read(parent.Id)!);

        Assert.True(new ProcessExitWaiter(processes, TimeProvider.System).Wait(started, TimeSpan.FromSeconds(30)));
        await parent.WaitForExitAsync(TestContext.Current.CancellationToken);
    }
}
