// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tasks.Composition;
using NetWasm.Compiler.Tasks.JavaScriptHosts;
using NetWasm.Hosting.Build.JavaScript;
using NetWasm.Hosting.Generation;

namespace NetWasm.Compiler.Tasks.MsBuild;

/// <summary>Writes the program's own part of its JavaScript host, and fails for a program that no host can start.</summary>
public sealed class NetWasmWriteHostProgramTask : Microsoft.Build.Utilities.Task
{
    private readonly IHostProgramFileWriter _programs;
    private readonly IHostGrantReader _grants;
    private readonly ITypeNameFileWriter _names;

    public NetWasmWriteHostProgramTask() : this(
        CompilerTaskComposition.CreateHostProgramFileWriter(), new HostGrantReader(), CompilerTaskComposition.CreateTypeNameFileWriter())
    { }

    internal NetWasmWriteHostProgramTask(IHostProgramFileWriter programs, IHostGrantReader grants, ITypeNameFileWriter names)
    {
        _programs = programs ?? throw new ArgumentNullException(nameof(programs));
        _grants = grants ?? throw new ArgumentNullException(nameof(grants));
        _names = names ?? throw new ArgumentNullException(nameof(names));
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

    // Whether the build lets the program use relaxed SIMD, which not every browser has.
    public bool RelaxedSimd { get; set; }

    // The project's NetWasmGarbageCollector, or empty for the runtime pack's default. Only a named one is known here, so a host
    // asks an unnamed collector for collections; one that never collects answers that it did not.
    public string GarbageCollector { get; set; } = string.Empty;

    // Whether the host takes the program's WASI imports from its raw adapter, over what the host's caller provides.
    public bool UsesAdapter { get; set; }

    // The type-symbols sidecar, or empty for a host that reads the sidecar itself, and where its names go as JSON for the
    // host of a program that does not read the sidecar itself.
    public string TypeSymbolsPath { get; set; } = string.Empty;
    public string TypeNamesOutputPath { get; set; } = string.Empty;

    [Output] public string ProgramPath { get; private set; } = string.Empty;
    // Whether the generated host has a file system, which its module then lets JavaScript mount files into.
    [Output] public bool MountsFiles { get; private set; }
    // The JSON file of type names, or empty when none was written.
    [Output] public string TypeNamesPath { get; private set; } = string.Empty;

    public override bool Execute()
    {
        ProgramPath = string.Empty;
        MountsFiles = false;
        TypeNamesPath = string.Empty;
        try
        {
            var output = Path.GetFullPath(OutputPath);
            var written = _programs.Write(new(
                InteropManifestPath,
                Target,
                ModulePath,
                FileAddress.Of(HostingJavaScriptRoot).TrimEnd('/'),
                output,
                _grants.Read(Clocks.Select(item => item.ItemSpec), Randomness, Network))
            {
                IsCommand = IsCommand,
                RelaxedSimd = RelaxedSimd,
                NeverCollects = string.Equals(GarbageCollector, RuntimeCollector.Bump.Name, StringComparison.Ordinal),
                UsesAdapter = UsesAdapter,
                ServedInterfaces = [.. ServedInterfaces.Select(item => new ServedWasiInterface(
                    item.ItemSpec,
                    item.GetMetadata("Path") is { Length: > 0 } path ? FileAddress.Of(path) : null))],
            });
            if (written.Unsupported is { } unsupported)
            {
                Log.LogError($"NWSDK133: No JavaScript host can run this app: {unsupported}.");
                return false;
            }
            if (TypeSymbolsPath.Length != 0 && !written.ReadsSymbols)
            {
                var names = Path.GetFullPath(TypeNamesOutputPath);
                _names.Write(TypeSymbolsPath, names);
                TypeNamesPath = names;
            }
            ProgramPath = output;
            MountsFiles = written.MountsFiles;
            Log.LogMessage(MessageImportance.Normal, "The JavaScript host is generated for this program.");
            return true;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK128: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }
}
