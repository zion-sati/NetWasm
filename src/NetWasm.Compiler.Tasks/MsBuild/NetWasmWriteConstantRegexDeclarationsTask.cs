// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using NetWasm.Compiler.Tasks.ConstantRegexes;
using MsBuildTask = Microsoft.Build.Utilities.Task;

namespace NetWasm.Compiler.Tasks.MsBuild;

// Writes [GeneratedRegex] declarations for the constant patterns the program's assemblies give Regex (NetWasmBuildTimeRegex).
// Without one it writes nothing.
public sealed class NetWasmWriteConstantRegexDeclarationsTask : MsBuildTask
{
    private readonly IConstantRegexCallReader _calls;
    private readonly IRegexDeclarationValidator _declarations;
    private readonly IGeneratedRegexSourceWriter _source;
    private readonly ITextArtifactWriter _files;

    public NetWasmWriteConstantRegexDeclarationsTask()
        : this(ConstantRegexFactory.Calls(), new RegexDeclarationValidator(), ConstantRegexFactory.Source(), new TextArtifactWriter())
    {
    }

    internal NetWasmWriteConstantRegexDeclarationsTask(IConstantRegexCallReader calls, IRegexDeclarationValidator declarations,
        IGeneratedRegexSourceWriter source, ITextArtifactWriter files)
    {
        _calls = calls ?? throw new ArgumentNullException(nameof(calls));
        _declarations = declarations ?? throw new ArgumentNullException(nameof(declarations));
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _files = files ?? throw new ArgumentNullException(nameof(files));
    }

    [Required]
    public ITaskItem[] Assemblies { get; set; } = [];

    [Required]
    public string SourcePath { get; set; } = string.Empty;

    [Output]
    public bool HasDeclarations { get; private set; }

    public override bool Execute()
    {
        try
        {
            var calls = Assemblies.Select(item => item.GetMetadata("FullPath")).Distinct(StringComparer.Ordinal)
                .SelectMany(path => _calls.Read(path)).Where(call => _declarations.Accepts(call.Declaration)).ToArray();
            HasDeclarations = calls.Length != 0;
            if (HasDeclarations)
                _files.Write(SourcePath, _source.Write(calls));
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or BadImageFormatException)
        {
            Log.LogError($"NWSDK125: Could not read the program's constant regex patterns: {exception.Message}");
            return false;
        }
    }
}
