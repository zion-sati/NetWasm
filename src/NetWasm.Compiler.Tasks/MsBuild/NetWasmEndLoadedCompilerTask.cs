// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using Microsoft.Build.Framework;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Compiler.Tasks.Composition;
using MsBuildTask = Microsoft.Build.Utilities.Task;

namespace NetWasm.Compiler.Tasks.MsBuild;

// Ends the compiler that a watched build left for the next edit, before this build writes or deletes the project's files.
public sealed class NetWasmEndLoadedCompilerTask : MsBuildTask
{
    private readonly ILoadedCompilerEnder _compilers;

    public NetWasmEndLoadedCompilerTask()
        : this(CompilerTaskComposition.CreateLoadedCompilerEnder())
    {
    }

    internal NetWasmEndLoadedCompilerTask(ILoadedCompilerEnder compilers) =>
        _compilers = compilers ?? throw new ArgumentNullException(nameof(compilers));

    // The file that names it.
    [Required]
    public string NotePath { get; set; } = string.Empty;

    public override bool Execute()
    {
        try
        {
            if (_compilers.End(Path.GetFullPath(NotePath)) is not { } running) return true;
            Log.LogError($"NWSDK147: Process {running.Id}, which dotnet watch uses to compile this project, does not end. " +
                "End dotnet watch or that process, and build again.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Log.LogError($"NWSDK147: Could not end the compiler that dotnet watch uses for this project: {exception.Message}");
        }
        return false;
    }
}
