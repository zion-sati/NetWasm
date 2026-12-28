// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Hosting.Build.MsBuild;

namespace NetWasm.Compiler.Tasks.MsBuild;

// Code splitting (docs/code-splitting.md): the lazily loaded pieces a build deploys, read from the list nwc wrote beside
// the core module, so a build that skips the link because nothing changed deploys the same pieces as the build that
// linked them. Each is the linked <output stem>.<piece>.lazy.wasm, deployed as <assembly>.<piece>.lazy.wasm.
public sealed class NetWasmReadLazyPiecesTask : Microsoft.Build.Utilities.Task
{
    private readonly ILazyPieceListReader _pieceLists;

    public NetWasmReadLazyPiecesTask()
        : this(new LazyPieceListReader())
    {
    }

    internal NetWasmReadLazyPiecesTask(ILazyPieceListReader pieceLists)
    {
        _pieceLists = pieceLists ?? throw new ArgumentNullException(nameof(pieceLists));
    }

    [Required]
    public string CoreModulePath { get; set; } = string.Empty;

    [Required]
    public string OutputPath { get; set; } = string.Empty;

    [Required]
    public string AssemblyName { get; set; } = string.Empty;

    // Each piece's linked module, with RelativePath, the name it deploys under.
    [Output]
    public ITaskItem[] LazyPieces { get; private set; } = [];

    public override bool Execute()
    {
        LazyPieces = [];
        try
        {
            var pieces = _pieceLists.Read(CoreModulePath, OutputPath);
            var missing = pieces.FirstOrDefault(piece => !File.Exists(piece.OutputPath));
            if (missing is not null)
            {
                Log.LogError($"NWSDK114: The build lists lazily loaded piece '{missing.Name}', but its module " +
                    $"'{missing.OutputPath}' does not exist. Rebuild the project.");
                return false;
            }
            LazyPieces = [.. pieces.Select(CreateItem)];
            return true;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK114: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }

    private TaskItem CreateItem(LazyPiece piece)
    {
        var item = LiteralItem.Of(Path.GetFullPath(piece.OutputPath));
        item.SetText("RelativePath", AssemblyName + "." + piece.Name + LazyPieceFiles.Suffix);
        return item;
    }
}
