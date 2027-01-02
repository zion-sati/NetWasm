// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using Microsoft.Build.Framework;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.FastEdits.Builds;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.HandOvers;
using MsBuildTask = Microsoft.Build.Utilities.Task;

namespace NetWasm.FastEdits.MsBuild;

/// <summary>Ends the edits since the last build, before this build reads or writes anything of the project.</summary>
public sealed class NetWasmEndEditsTask : MsBuildTask
{
    private readonly IBuildStarter _builds;

    public NetWasmEndEditsTask()
        : this(Create())
    {
    }

    internal NetWasmEndEditsTask(IBuildStarter builds) => _builds = builds ?? throw new ArgumentNullException(nameof(builds));

    /// <summary>The folder of the project's edits.</summary>
    [Required]
    public string Folder { get; set; } = "";

    /// <summary>A file that nwc's step writes.</summary>
    [Required]
    public string Output { get; set; } = "";

    /// <summary>What tells this build from others.</summary>
    [Output]
    public string Identity { get; private set; } = "";

    public override bool Execute()
    {
        try
        {
            Identity = _builds.Start(Path.GetFullPath(Folder), Path.GetFullPath(Output));
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Log.LogError($"NWSDK148: Could not end the edits that dotnet watch made since the last build: {exception.Message}");
            return false;
        }
    }

    private static BuildStarter Create()
    {
        var clock = TimeProvider.System;
        IRunningProcessReader processes = OperatingSystem.IsWindows()
            ? new WindowsRunningProcessReader(new WindowsProcessOpener())
            : new RunningProcessReader(OperatingSystem.IsLinux() ? new LinuxProgramPathReader() : new ModuleProgramPathReader(), new ProcessStartReader());
        IProcessExitWaiter exits = OperatingSystem.IsWindows() ? new ProcessHandleExitWaiter(new WindowsProcessOpener(), clock) : new ProcessExitWaiter(processes, clock);
        return new(new FileLocker(new FileLockFactory(), clock), new EditProcessEnder(OwnFiles.Reader(), processes, new ProcessEnder(processes, withChildren: true), exits), new EditFolderCleaner());
    }
}
