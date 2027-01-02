// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using NetWasm.Runtime.Pack.Materialization;
using NetWasm.Runtime.Pack.MsBuild;

namespace NetWasm.Runtime.Pack.Composition;

internal static class RuntimeMaterializationComposition
{
    public static INativeLibraryItemReader CreateNativeLibraryItemReader() => new NativeLibraryItemReader();

    // A linked runtime is a few hundred kilobytes, so this keeps those of many projects and optimization levels.
    private const long SharedCacheCapacityBytes = 128L * 1024 * 1024;

    public static IRuntimeToolStampReader CreateToolStampReader() => new RuntimeToolStampReader();

    // sharedCacheDirectory: the cache all of the user's projects share, or null for each project's own alone.
    public static IRuntimeModuleMaterializer Create(string? sharedCacheDirectory = null)
    {
        var writer = new RuntimeArtifactWriter();
        return new RuntimeModuleMaterializer(
            new RuntimePackManifestReader(new RuntimePackManifestParser()),
            new RuntimePackTargetSelector(new RuntimeOptimizationPolicyResolver()),
            new RuntimeLayoutReader(),
            new RuntimeMemoryLayoutCalculator(new RuntimeMemoryPlanBuilder()),
            new RuntimeAssetDigestVerifier(),
            new RuntimeLinkArgumentBuilder(new RuntimeLinkExportPlanBuilder()),
            new RuntimeOptimizationArgumentBuilder(new RuntimeOptimizationPolicyResolver()),
            new RuntimeMaterializationCacheKeyBuilder(),
            CreateCacheReader(sharedCacheDirectory),
            CreateCacheWriter(sharedCacheDirectory),
            new RuntimeArtifactPublisher(new Sha256ArtifactDigestCalculator(), writer),
            writer,
            new RuntimeInlineIntentWriter(),
            new CommandInvoker(new ToolOutputExcerptFormatter()),
            new Sha256ArtifactDigestCalculator(),
            CreateNativeMaterializer(sharedCacheDirectory),
            new ResponseFileLinkerCommandFactory(new ResponseFileWriter(new LlvmResponseFileArgumentQuoter())),
            new RuntimeSystemImportPartitioner(),
            new RuntimeLinkExportPlanBuilder());
    }

    public static IRuntimeNativeModuleMaterializer CreateNativeMaterializer(string? sharedCacheDirectory = null)
    {
        var writer = new RuntimeArtifactWriter();
        return new RuntimeNativeModuleMaterializer(
            new RuntimeNativeLibraryResolver(new RuntimeNativeArchiveReader()),
            new RuntimeNativeProviderSelector(),
            new RuntimeMemoryPlanBuilder(),
            new RuntimeNativeArchiveValidationArgumentBuilder(),
            new RuntimeLinkArgumentBuilder(new RuntimeLinkExportPlanBuilder()),
            new RuntimeOptimizationArgumentBuilder(new RuntimeOptimizationPolicyResolver()),
            new LinkedRuntimeModuleReader(),
            new LinkedMemoryLayoutCalculator(new LinkedMemoryLayoutValidator()),
            new LinkedMemoryLayoutValidator(),
            new LinkerSymbolTraceReader(),
            new RuntimeNativeBindingValidator(),
            new RuntimeMaterializationCacheKeyBuilder(),
            CreateCacheReader(sharedCacheDirectory),
            CreateCacheWriter(sharedCacheDirectory),
            new RuntimeArtifactPublisher(new Sha256ArtifactDigestCalculator(), writer),
            writer,
            new RuntimeInlineIntentWriter(),
            new RuntimeArtifactReader(),
            new RuntimeNativeArchiveSnapshotter(new RuntimeNativeArchiveReader()),
            new CommandInvoker(new ToolOutputExcerptFormatter()),
            new RuntimeNativeLinkWorkspaceFactory(),
            new RuntimeLinkExportPlanBuilder(),
            new RuntimeLinkedImportValidator(new RuntimeNativeValidationProfileValidator()),
            new RuntimeNativeModuleValidator(new RuntimeNativeValidationArgumentBuilder(new RuntimeNativeValidationProfileValidator()), new CommandInvoker(new ToolOutputExcerptFormatter())),
            new RuntimeNativeValidationProfileValidator(),
            new RuntimeNativeArchiveFeatureValidator(
                new RuntimeNativeModuleValidator(new RuntimeNativeValidationArgumentBuilder(new RuntimeNativeValidationProfileValidator()), new CommandInvoker(new ToolOutputExcerptFormatter())),
                new RuntimeArtifactReader()),
            new ResponseFileLinkerCommandFactory(new ResponseFileWriter(new LlvmResponseFileArgumentQuoter())),
            new RuntimeExceptionHandlingTranslator(new CommandInvoker(new ToolOutputExcerptFormatter())),
            new RuntimeEnvImportRelocator(),
            new RuntimeIndirectCallRedirector(),
            new RuntimeUndefinedSymbolReporter());
    }

    public static IRuntimeMaterializationCacheReader CreateCacheReader(string? sharedCacheDirectory)
    {
        var entries = new RuntimeMaterializationCacheReader();
        return sharedCacheDirectory is null
            ? entries
            : new SharedRuntimeMaterializationCacheReader(
                entries, new RuntimeMaterializationCacheUseMarker(), sharedCacheDirectory);
    }

    public static IRuntimeMaterializationCacheWriter CreateCacheWriter(string? sharedCacheDirectory)
    {
        var entries = new RuntimeMaterializationCacheWriter();
        return sharedCacheDirectory is null
            ? entries
            : new SharedRuntimeMaterializationCacheWriter(
                entries, new RuntimeMaterializationCacheTrimmer(SharedCacheCapacityBytes), sharedCacheDirectory);
    }
}
