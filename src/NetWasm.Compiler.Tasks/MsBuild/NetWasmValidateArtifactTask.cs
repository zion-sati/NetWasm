// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.Compiler.Tasks.Composition;

namespace NetWasm.Compiler.Tasks.MsBuild;

public sealed class NetWasmValidateArtifactTask : CompilerArtifactManifestTaskBase
{
    private readonly ICompilerArtifactManifestTaskRequestBuilder _requestBuilder;
    private readonly ICompilerArtifactManifestValidator _validator;

    public string? NativeCallbackObjectPath { get; set; }

    public NetWasmValidateArtifactTask()
        : this(
            CompilerTaskComposition.CreateArtifactManifestTaskRequestBuilder(),
            CompilerTaskComposition.CreateArtifactManifestValidator())
    {
    }

    internal NetWasmValidateArtifactTask(
        ICompilerArtifactManifestTaskRequestBuilder requestBuilder,
        ICompilerArtifactManifestValidator validator)
    {
        _requestBuilder = requestBuilder ?? throw new ArgumentNullException(nameof(requestBuilder));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public override bool Execute()
    {
        try
        {
            var callbackArtifacts = string.IsNullOrWhiteSpace(NativeCallbackObjectPath) ||
                !File.Exists(NativeCallbackObjectPath)
                ? ImmutableArray<CompilerArtifactManifestTaskArtifact>.Empty
                : [CreateNativeCallbackSupportArtifact(
                    NativeCallbackObjectPath)];
            var request = _requestBuilder.Build(CreateManifestTaskInput(callbackArtifacts));
            SetResolvedArtifacts(_validator.Validate(new(request, ArtifactManifestPath)));
            return true;
        }
        catch (StaleCompilerArtifactManifestException stale)
        {
            Log.LogError($"NWSDK003: NetWasm artifact manifest is stale because {stale.Reason}; rebuild the application.");
            return false;
        }
        catch (Exception exception)
        {
            Log.LogError("NWSDK003: NetWasm artifact manifest is missing, invalid, or stale; rebuild the application. " +
                TaskFailureText.Describe(exception));
            return false;
        }
    }

}
