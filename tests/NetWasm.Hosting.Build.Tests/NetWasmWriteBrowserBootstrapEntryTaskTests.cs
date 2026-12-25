// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Utilities;
using NetWasm.Hosting.Build.JavaScript;
using NetWasm.Hosting.Build.MsBuild;

namespace NetWasm.Hosting.Build.Tests;

public sealed class NetWasmWriteBrowserBootstrapEntryTaskTests
{
    [Fact]
    public void GivesTheWriterFullPathsAndModules()
    {
        var writer = new Writer(_ => { });

        Assert.True(Create(writer, new()).Execute());

        var request = writer.Request!;
        Assert.Equal(Path.GetFullPath("browser.mjs"), request.HostingBrowserModulePath);
        Assert.Equal(Path.GetFullPath("entry.mjs"), request.OutputPath);
        Assert.Equal(new BrowserJavaScriptModule("app:clock", Path.GetFullPath("clock.mjs")), Assert.Single(request.Modules));
    }

    [Fact]
    public void AFailedWriteIsABuildError()
    {
        var build = new RecordingBuildEngine();

        Assert.False(Create(new Writer(_ => throw new ArgumentException("repeated")), build).Execute());

        var error = Assert.Single(build.Errors);
        Assert.StartsWith("NWSDK042: ", error, StringComparison.Ordinal);
        Assert.Contains("repeated", error, StringComparison.Ordinal);
    }

    [Fact]
    public void ItNeedsAWriterAndHasOne()
    {
        Assert.Throws<ArgumentNullException>(() => new NetWasmWriteBrowserBootstrapEntryTask(null!));
        Assert.NotNull(new NetWasmWriteBrowserBootstrapEntryTask());
    }

    private static NetWasmWriteBrowserBootstrapEntryTask Create(IBrowserBootstrapEntryWriter writer, RecordingBuildEngine build)
    {
        var module = new TaskItem("clock.mjs");
        module.SetMetadata("Module", "app:clock");
        return new(writer) { BuildEngine = build, HostingBrowserModulePath = "browser.mjs", OutputPath = "entry.mjs", Modules = [module] };
    }

    private sealed class Writer(Action<BrowserBootstrapEntryRequest> write) : IBrowserBootstrapEntryWriter
    {
        public BrowserBootstrapEntryRequest? Request { get; private set; }

        public void Write(BrowserBootstrapEntryRequest request)
        {
            Request = request;
            write(request);
        }
    }
}
