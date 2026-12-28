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

    // Whether this build has to expect another nwc, which still waited for the one that ended.
    [Output]
    public bool Ended { get; private set; }

    public override bool Execute()
    {
        try
        {
            if (_compilers.End(Path.GetFullPath(NotePath), process => Log.LogMessage(MessageImportance.High,
                $"NetWasm: Waiting for process {process.Id}, which compiles this project for dotnet watch, to end...")) is not { } reason) return Ended = true;
            Log.LogError($"NWSDK147: {reason}.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Log.LogError($"NWSDK147: Could not end the compiler that dotnet watch uses for this project: {exception.Message}");
        }
        return false;
    }
}
