// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using NetWasm.Compiler.Tasks.Composition;
using NetWasm.Compiler.Tasks.JavaScriptHosts;
using NetWasm.Hosting.Generation;

namespace NetWasm.Compiler.Tasks.MsBuild;

/// <summary>
/// Writes the program's own part of its JavaScript host. <see cref="ProgramPath"/> stays empty for a program that uses
/// something a generated host does not serve yet, and the build log says what.
/// </summary>
public sealed class NetWasmWriteHostProgramTask : Microsoft.Build.Utilities.Task
{
    private readonly IHostProgramFileWriter _programs;

    public NetWasmWriteHostProgramTask() : this(CompilerTaskComposition.CreateHostProgramFileWriter()) { }

    internal NetWasmWriteHostProgramTask(IHostProgramFileWriter programs)
    {
        _programs = programs ?? throw new ArgumentNullException(nameof(programs));
    }

    [Required] public string InteropManifestPath { get; set; } = string.Empty;
    [Required] public string Target { get; set; } = string.Empty;
    [Required] public string ModulePath { get; set; } = string.Empty;
    [Required] public string HostingJavaScriptRoot { get; set; } = string.Empty;
    [Required] public string OutputPath { get; set; } = string.Empty;
    // The project's grants: wall and monotonic, whether it grants the host's random source, and allowAll or denyAll.
    public ITaskItem[] Clocks { get; set; } = [];
    public bool Randomness { get; set; }
    public string Network { get; set; } = string.Empty;
    // The WASI interfaces the app serves: each one's module file in Path, or none for a module given at the start.
    public ITaskItem[] ServedInterfaces { get; set; } = [];
    // Whether the host runs the program's Main.
    public bool IsCommand { get; set; }

    // Whether the host takes the program's WASI imports from its raw adapter, over what the host's caller provides.
    public bool UsesAdapter { get; set; }

    [Output] public string ProgramPath { get; private set; } = string.Empty;
    // What a generated host does not serve yet, or empty when it was written.
    [Output] public string UnsupportedFeature { get; private set; } = string.Empty;

    // Whether the generated host has a file system, which its module then lets JavaScript mount files into.
    [Output] public bool MountsFiles { get; private set; }

    public override bool Execute()
    {
        ProgramPath = string.Empty;
        UnsupportedFeature = string.Empty;
        MountsFiles = false;
        try
        {
            var output = Path.GetFullPath(OutputPath);
            var clocks = Clocks.Select(item => item.ItemSpec).ToHashSet(StringComparer.Ordinal);
            var written = _programs.Write(new(
                InteropManifestPath,
                Target,
                ModulePath,
                new Uri(Path.GetFullPath(HostingJavaScriptRoot)).AbsoluteUri.TrimEnd('/'),
                output,
                new(clocks.Contains("wall"), clocks.Contains("monotonic"), Randomness, Network == "allowAll"))
            {
                IsCommand = IsCommand,
                UsesAdapter = UsesAdapter,
                ServedInterfaces = [.. ServedInterfaces.Select(item => new ServedWasiInterface(
                    item.ItemSpec,
                    item.GetMetadata("Path") is { Length: > 0 } path ? new Uri(Path.GetFullPath(path)).AbsoluteUri : null))],
            });
            if (written.Unsupported is not { } unsupported)
            {
                ProgramPath = output;
                MountsFiles = written.MountsFiles;
                Log.LogMessage(MessageImportance.Normal, "The JavaScript host is generated for this program.");
            }
            else
            {
                UnsupportedFeature = unsupported;
                Log.LogMessage(MessageImportance.Normal, $"The general JavaScript host is used: {unsupported}.");
            }
            return true;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK128: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }
}
