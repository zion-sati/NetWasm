// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using NetWasm.Compiler.Metadata.CallReplacements;
using NetWasm.Compiler.Tasks.ConstantRegexes;
using MsBuildTask = Microsoft.Build.Utilities.Task;

namespace NetWasm.Compiler.Tasks.MsBuild;

// Lists, for the compiler, the calls that build a regex from a constant pattern and the compiled declaration each calls instead.
public sealed class NetWasmWriteRegexCallReplacementsTask : MsBuildTask
{
    private readonly IRegexCallReplacementReader _replacements;
    private readonly ICallReplacementListWriter _list;
    private readonly ITextArtifactWriter _files;

    public NetWasmWriteRegexCallReplacementsTask()
        : this(ConstantRegexFactory.Replacements(), new CallReplacementListWriter(), new TextArtifactWriter())
    {
    }

    internal NetWasmWriteRegexCallReplacementsTask(IRegexCallReplacementReader replacements, ICallReplacementListWriter list,
        ITextArtifactWriter files)
    {
        _replacements = replacements ?? throw new ArgumentNullException(nameof(replacements));
        _list = list ?? throw new ArgumentNullException(nameof(list));
        _files = files ?? throw new ArgumentNullException(nameof(files));
    }

    // The program's assemblies the compiler gets.
    [Required]
    public ITaskItem[] Assemblies { get; set; } = [];

    [Required]
    public string GeneratedAssembly { get; set; } = string.Empty;

    [Required]
    public string ListPath { get; set; } = string.Empty;

    public override bool Execute()
    {
        try
        {
            var replacements = _replacements.Read(
                Assemblies.Select(item => item.GetMetadata("FullPath")).Distinct(StringComparer.Ordinal), GeneratedAssembly);
            _files.Write(ListPath, _list.Write(replacements));
            Log.LogMessage(MessageImportance.Normal, "NetWasm: {0} calls use a regex compiled at build time.", replacements.Length);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or BadImageFormatException)
        {
            Log.LogError($"NWSDK126: Could not list the calls that use a compiled regex: {exception.Message}");
            return false;
        }
    }
}
