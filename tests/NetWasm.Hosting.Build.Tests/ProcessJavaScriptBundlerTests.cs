// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.Tests;

public sealed class ProcessJavaScriptBundlerTests
{
    [Theory]
    [InlineData(true, "true")]
    [InlineData(false, "false")]
    public void BuildsExactArgumentVector(bool minify, string argument)
    {
        using var directory = TemporaryDirectory.Create();
        var output = Path.Combine(directory.Path, "bundle.mjs");
        var process = new RecordingProcess(request => File.WriteAllText(output, "bundle"));
        var subject = new ProcessJavaScriptBundler(process);

        subject.Bundle(new(
            Path.Combine(directory.Path, "node"),
            Path.Combine(directory.Path, "bundle-command.mjs"),
            Path.Combine(directory.Path, "entry.mjs"),
            output,
            "browser",
            minify));

        Assert.Equal<string>(
            [
                "bundle",
                Path.Combine(directory.Path, "entry.mjs"),
                "--output",
                output,
                "--platform",
                "browser",
                "--minify",
                argument,
            ],
            process.Request!.Arguments);
    }

    [Fact]
    public void RejectsInvalidRequestsBeforeProcessExecution()
    {
        var process = new RecordingProcess(_ => Assert.Fail("Must not execute."));
        var subject = new ProcessJavaScriptBundler(process);
        var absolute = Path.GetFullPath("tool");

        Assert.Throws<ArgumentException>(() => subject.Bundle(new(
            absolute, absolute, absolute, absolute, "universal", false)));
        Assert.Throws<ArgumentException>(() => subject.Bundle(new(
            "node", absolute, absolute, absolute, "node", false)));
        Assert.Null(process.Request);
    }

    [Fact]
    public void ABundlerThatWritesNothingFails()
    {
        using var directory = TemporaryDirectory.Create();
        var path = Path.Combine(directory.Path, "tool");

        var error = Assert.Throws<InvalidOperationException>(() => new ProcessJavaScriptBundler(new RecordingProcess(_ => { })).Bundle(
            new(path, path, path, Path.Combine(directory.Path, "bundle.mjs"), "node", false)));

        Assert.Equal("The NetWasm JavaScript bundler produced no output.", error.Message);
    }

    [Fact]
    public void RejectsMissingProcessCapability()
    {
        Assert.Throws<ArgumentNullException>(() => new ProcessJavaScriptBundler(null!));
        Assert.NotNull(new ProcessJavaScriptBundler());
    }

    private sealed class RecordingProcess(Action<JavaScriptProcessRequest> run) :
        IJavaScriptProcessRunner
    {
        public JavaScriptProcessRequest? Request { get; private set; }

        public void Run(JavaScriptProcessRequest request)
        {
            Request = request;
            run(request);
        }
    }
}
