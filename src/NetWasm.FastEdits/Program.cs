// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.FastEdits.Builds;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.Hosting;

namespace NetWasm.FastEdits;

internal static class Program
{
    // The one argument is the folder of the project's edits. The development server starts this program after a build and ends it by
    // closing its input. If it ends in any other way, a build is needed.
    internal static Task<int> Main(string[] args) => MainAsync(args, Console.OpenStandardInput(), Console.OpenStandardOutput(), Environment.Exit);

    /// <param name="exit">A thread that a generator, an analyzer or a task started would keep the process running after <see cref="Main"/>.</param>
    internal static async Task<int> MainAsync(string[] args, Stream input, Stream output, Action<int> exit)
    {
        if (args is not [var folder]) return 2;
        await RunAsync(folder, input, output).ConfigureAwait(false);
        exit(0);
        return 0;
    }

    internal static async Task RunAsync(string folder, Stream input, Stream output)
    {
        // Generators, analyzers and tasks may write to the console, and the server reads what this process writes there.
        await using var file = new LogWriter(folder);
        // The console and this program are one writer with one lock, whichever thread writes. The console would lock each stream alone.
        var log = TextWriter.Synchronized(file);
        Console.SetIn(TextReader.Null);
        Console.SetOut(log);
        Console.SetError(log);
        var note = Path.Combine(folder, EditProcessNames.Note);
        LeaveNote(note);
        var server = new ServerWriter(output);
        var session = new ComposedSession(new SessionComposer(server));
        var host = new SessionHost(new SessionNoteReader(folder, OwnFiles.Reader()), session, session, server, log);
        await new ServerSession(new ServerReader(input), host, TimeProvider.System, log).RunAsync().ConfigureAwait(false);
        // It may end because this was too much for the machine.
        Func<long> held = static () => Environment.WorkingSet;
        new LargerMemoryWriter(new LastMemoryWriter(held), new LastMemoryReader(), new LastMemoryChecker(TimeProvider.System), held).Write(note);
    }

    // A build that this process holds up ends it.
    private static void LeaveNote(string path)
    {
        IRunningProcessReader processes = OperatingSystem.IsWindows()
            ? new WindowsRunningProcessReader(new WindowsProcessOpener())
            : new RunningProcessReader(OperatingSystem.IsLinux() ? new LinuxProgramPathReader() : new ModuleProgramPathReader(), new ProcessStartReader());
        File.Delete(path);
        OwnFileWriter.Write(path, JsonSerializer.SerializeToUtf8Bytes(processes.Read(Environment.ProcessId)!, SessionNoteJsonContext.Default.RunningProcess));
    }
}
