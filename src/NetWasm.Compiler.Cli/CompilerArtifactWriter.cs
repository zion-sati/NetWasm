// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using NetWasm.Compiler.Cli.Artifacts;

namespace NetWasm.Compiler.Cli;

// The files one compilation writes: the sidecars the options ask for, then the
// core module. Every check comes before the first write. Native callbacks need
// the runtime layout that names their object file.
internal sealed record CompilerArtifactWriteRequest(
    ManagedModuleCompilation Compilation,
    string CoreModulePath,
    string CallbackObjectPath)
{
    public string? RuntimeLayoutPath { get; init; }
    public string? InteropManifestPath { get; init; }
    public string? CompilerMetadataPath { get; init; }
    public string? TypeSymbolsPath { get; init; }
    public string? MethodSymbolsPath { get; init; }
    public string? NameDigestsPath { get; init; }
    public SymbolFilesInPlace? SymbolsInPlace { get; init; }
}

internal interface ICompilerArtifactWriter
{
    void Write(CompilerArtifactWriteRequest request);
}

internal sealed class CompilerArtifactWriter(
    ICompilerArtifactValidator validator,
    ICompilerSymbolSidecarSelector symbols,
    ICompilerRuntimeLayoutBuilder layouts,
    ICompilerMetadataSidecarBuilder metadata,
    ICompilerCallbackObjectWriter callbackObjects,
    ILazyPieceWriter pieces,
    ICoreModuleFileWriter coreModules,
    IBinaryFileWriter binaryFiles,
    ITextFileWriter textFiles) : ICompilerArtifactWriter
{
    private readonly ICompilerArtifactValidator _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    private readonly ICompilerSymbolSidecarSelector _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly ICompilerRuntimeLayoutBuilder _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly ICompilerMetadataSidecarBuilder _metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
    private readonly ICompilerCallbackObjectWriter _callbackObjects = callbackObjects ??
        throw new ArgumentNullException(nameof(callbackObjects));
    private readonly ILazyPieceWriter _pieces = pieces ?? throw new ArgumentNullException(nameof(pieces));
    private readonly ICoreModuleFileWriter _coreModules = coreModules ?? throw new ArgumentNullException(nameof(coreModules));
    private readonly IBinaryFileWriter _binaryFiles = binaryFiles ?? throw new ArgumentNullException(nameof(binaryFiles));
    private readonly ITextFileWriter _textFiles = textFiles ?? throw new ArgumentNullException(nameof(textFiles));

    public void Write(CompilerArtifactWriteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        _validator.Validate(request);
        var symbols = _symbols.Select(request);
        var compilation = request.Compilation;
        var layout = _layouts.Build(compilation, request.CallbackObjectPath);

        _callbackObjects.Write(request.CallbackObjectPath, compilation.NativeCallbackSupport);
        WriteJson(request.RuntimeLayoutPath, layout, CompilerArtifactJsonContext.Sidecars.CompilerRuntimeLayout);
        WriteJson(
            request.InteropManifestPath,
            compilation.InteropManifest,
            CompilerArtifactJsonContext.Sidecars.HostInteropManifest);
        if (symbols.Type is { } type)
        {
            _binaryFiles.Write(type.Path, type.Artifact.Bytes);
        }
        WriteJson(
            request.CompilerMetadataPath,
            _metadata.Build(compilation),
            CompilerArtifactJsonContext.Sidecars.CompilerMetadataSidecar);
        if (symbols.Method is { } method)
        {
            _binaryFiles.Write(method.Path, method.Artifact.Bytes);
        }
        _pieces.Write(request.CoreModulePath, compilation.Pieces);
        // The core module is written last, so a complete module means complete sidecars.
        _coreModules.Write(request.CoreModulePath, compilation);
    }

    private void WriteJson<T>(string? path, T value, JsonTypeInfo<T> typeInfo)
    {
        if (path is not null)
        {
            _textFiles.Write(path, JsonSerializer.Serialize(value, typeInfo));
        }
    }
}
