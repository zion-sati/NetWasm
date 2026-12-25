// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Hosting.Build.JavaScript;
using NetWasm.Hosting.Build.MsBuild;

namespace NetWasm.Hosting.Build.Tests;

public sealed class NetWasmBundleJavaScriptTaskTests
{
    [Fact]
    public void BundlesTheEntryAndNamesTheBundle()
    {
        var bundler = new Bundler(_ => { });
        var task = Create(bundler, new());

        Assert.True(task.Execute());

        var output = Path.GetFullPath("page.mjs");
        Assert.Equal(
            new JavaScriptBundleRequest(
                Path.GetFullPath("node"), Path.GetFullPath("bundle.mjs"), Path.GetFullPath("entry.mjs"), output, "browser", true),
            bundler.Request);
        Assert.Equal(output, task.BundlePath);
    }

    [Fact]
    public void AFailedBundleIsABuildError()
    {
        var build = new RecordingBuildEngine();
        var task = Create(new Bundler(_ => throw new InvalidOperationException("no output")), build);

        Assert.False(task.Execute());

        var error = Assert.Single(build.Errors);
        Assert.StartsWith("NWSDK041: ", error, StringComparison.Ordinal);
        Assert.Contains("no output", error, StringComparison.Ordinal);
        Assert.Empty(task.BundlePath);
    }

    [Fact]
    public void ItNeedsABundlerAndHasOne()
    {
        Assert.Throws<ArgumentNullException>(() => new NetWasmBundleJavaScriptTask(null!));
        Assert.NotNull(new NetWasmBundleJavaScriptTask());
    }

    private static NetWasmBundleJavaScriptTask Create(IJavaScriptBundler bundler, RecordingBuildEngine build) => new(bundler)
    {
        BuildEngine = build,
        NodePath = "node",
        CommandPath = "bundle.mjs",
        EntryPath = "entry.mjs",
        OutputPath = "page.mjs",
        Platform = "browser",
        Minify = true,
    };

    private sealed class Bundler(Action<JavaScriptBundleRequest> bundle) : IJavaScriptBundler
    {
        public JavaScriptBundleRequest? Request { get; private set; }

        public void Bundle(JavaScriptBundleRequest request)
        {
            Request = request;
            bundle(request);
        }
    }
}
