// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.TestInfrastructure;

internal static class RunningProcesses
{
    public static ILoadedCompilerNoteReader Notes { get; } = new LoadedCompilerNoteReader(new LoadedCompilerNoteFileReader(FileAttempts.OfThisSystem));

    // As a build ends one, but for what ends the process by force.
    public static ILoadedCompilerEnder EnderWith(IProcessEnder ender) => new LoadedCompilerEnder(new LoadedCompilerNoteFileReader(FileAttempts.OfThisSystem),
        new LoadedCompilerNoteFileDeleter(FileAttempts.OfThisSystem), new LoadedCompilerNoteFileRestorer(FileAttempts.OfThisSystem), Reader,
        new LoadedCompilerCaller(new PipeConnector(), new MessageReader(), new MessageWriter(), new BuildVerdict(), TimeProvider.System),
        Exits, ender, new PipeFileLocator(), new NoPipeFinder(), TimeProvider.System);

    private static IProgramPathReader Programs => OperatingSystem.IsLinux() ? new LinuxProgramPathReader() : new ModuleProgramPathReader();

    public static IRunningProcessReader Reader { get; } = OperatingSystem.IsWindows() ? new WindowsRunningProcessReader(new WindowsProcessOpener()) : new RunningProcessReader(Programs, new ProcessStartReader());

    public static IProcessExitWaiter Exits { get; } = OperatingSystem.IsWindows() ? new ProcessHandleExitWaiter(new WindowsProcessOpener(), TimeProvider.System) : new ProcessExitWaiter(Reader, TimeProvider.System);
}
