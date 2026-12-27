// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Threading.Tasks;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.Hosting;
using NetWasm.FastEdits.Sessions;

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
        var notes = new SessionNoteReader(folder, OwnFiles());
        var first = notes.Read();
        AssemblyLoadContext.Default.Resolving += new BuildAssemblyResolver(first.CompilerFolder, first.BuildFolder).Load;
        await HostAsync(notes, first, input, output, log).ConfigureAwait(false);
    }

    // Everything from here on needs the C# compiler.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Task HostAsync(SessionNoteReader notes, SessionNote first, Stream input, Stream output, TextWriter log) =>
        HostComposition.Create(notes, first, input, output, log).RunAsync();

    private static UnixOwnFileReader OwnFiles() => OperatingSystem.IsWindows() ? throw new PlatformNotSupportedException() : new UnixOwnFileReader();
}
