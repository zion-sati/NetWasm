// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.Compiler.Tasks.Composition;
using NetWasm.Hosting.Build.Digests;

namespace NetWasm.Compiler.Tasks.MsBuild;

// Records what one compilation wrote in the artifact manifest, including the
// native callback object when nwc wrote one, and publishes the resolved artifacts.
public sealed class NetWasmWriteCompileArtifactManifestTask : CompilerArtifactManifestTaskBase
{
    private readonly ICompilerArtifactManifestTaskRequestBuilder _requestBuilder;
    private readonly ICompilerArtifactManifestBuilder _manifestBuilder;
    private readonly ICompilerArtifactManifestWriter _manifestWriter;
    private readonly IFileDigestKeeper _digests;

    public NetWasmWriteCompileArtifactManifestTask()
    {
        _requestBuilder = CompilerTaskComposition.CreateArtifactManifestTaskRequestBuilder();
        var digests = FileDigestReaderFactory.Create(() => FileDigestNotesPath);
        _manifestBuilder = CompilerTaskComposition.CreateArtifactManifestBuilder(digests);
        _digests = digests;
        _manifestWriter = CompilerTaskComposition.CreateArtifactManifestWriter();
    }

    internal NetWasmWriteCompileArtifactManifestTask(
        ICompilerArtifactManifestTaskRequestBuilder requestBuilder,
        ICompilerArtifactManifestBuilder manifestBuilder,
        ICompilerArtifactManifestWriter manifestWriter,
        IFileDigestKeeper digests)
    {
        _requestBuilder = requestBuilder ?? throw new ArgumentNullException(nameof(requestBuilder));
        _manifestBuilder = manifestBuilder ?? throw new ArgumentNullException(nameof(manifestBuilder));
        _manifestWriter = manifestWriter ?? throw new ArgumentNullException(nameof(manifestWriter));
        _digests = digests ?? throw new ArgumentNullException(nameof(digests));
    }

    public string? NativeCallbackObjectPath { get; set; }

    // Where this build notes the digests of the files it read, so that the next one reads only those that changed; nothing for
    // a build that notes none.
    public string? FileDigestNotesPath { get; set; }

    public override bool Execute()
    {
        try
        {
            var callbackArtifacts = string.IsNullOrWhiteSpace(NativeCallbackObjectPath) ||
                !File.Exists(NativeCallbackObjectPath)
                ? ImmutableArray<CompilerArtifactManifestTaskArtifact>.Empty
                : [CreateNativeCallbackSupportArtifact(NativeCallbackObjectPath)];
            var result = _manifestBuilder.Build(_requestBuilder.Build(CreateManifestTaskInput(callbackArtifacts)));
            _manifestWriter.Write(new(ArtifactManifestPath, result.Manifest));
            SetResolvedArtifacts(result);
            _digests.Keep();
            return true;
        }
        catch (Exception exception)
        {
            Log.LogError(TaskFailureText.Describe(exception));
            return false;
        }
    }
}
