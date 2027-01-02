// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Text;
using Microsoft.VisualStudio.TestPlatform.ObjectModel;
using Microsoft.VisualStudio.TestPlatform.ObjectModel.Adapter;
using Microsoft.VisualStudio.TestPlatform.ObjectModel.Logging;
using NetWasm.Hosting.Execution;

namespace NetWasm.Testing.VSTest.Tests.Adapter;

[FileExtension(".dll")]
[DefaultExecutorUri(SyntheticNetWasmTestExecutor.ExecutorUri)]
public sealed class SyntheticNetWasmTestDiscoverer : ITestDiscoverer
{
    public void DiscoverTests(
        IEnumerable<string> sources,
        IDiscoveryContext discoveryContext,
        IMessageLogger logger,
        ITestCaseDiscoverySink discoverySink)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(discoverySink);
        foreach (var source in sources)
        {
            discoverySink.SendTestCase(SyntheticNetWasmTestExecutor.CreateTestCase(source));
        }
    }
}

/// <summary>Runs a test project's program through the hosting client: the one test passes when the program exits with 0.</summary>
[ExtensionUri(ExecutorUri)]
public sealed class SyntheticNetWasmTestExecutor : ITestExecutor, IDisposable
{
    internal const string ExecutorUri = "executor://NetWasm/GenericVSTestContract/v1";

    private readonly INetWasmArtifactClient _client;
    private readonly CancellationTokenSource _cancellation = new();

    // VSTest creates an executor with no arguments.
    public SyntheticNetWasmTestExecutor()
        : this(new NetWasmArtifactClient())
    {
    }

    internal SyntheticNetWasmTestExecutor(INetWasmArtifactClient client) =>
        _client = client ?? throw new ArgumentNullException(nameof(client));

    public void RunTests(
        IEnumerable<TestCase>? tests,
        IRunContext? runContext,
        IFrameworkHandle? frameworkHandle)
    {
        ArgumentNullException.ThrowIfNull(tests);
        ArgumentNullException.ThrowIfNull(frameworkHandle);
        foreach (var test in tests)
        {
            Record(test, frameworkHandle);
        }
    }

    public void RunTests(
        IEnumerable<string>? sources,
        IRunContext? runContext,
        IFrameworkHandle? frameworkHandle)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(frameworkHandle);
        foreach (var source in sources)
        {
            Record(CreateTestCase(source), frameworkHandle);
        }
    }

    public void Cancel() => _cancellation.Cancel();

    public void Dispose() => _cancellation.Dispose();

    internal static TestCase CreateTestCase(string source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        return new TestCase(
            "NetWasm.GenericVSTest.Contract",
            new Uri(ExecutorUri),
            source);
    }

    private void Record(TestCase test, IFrameworkHandle frameworkHandle)
    {
        frameworkHandle.RecordStart(test);
        var result = Run(test);
        frameworkHandle.RecordResult(result);
        frameworkHandle.RecordEnd(test, result.Outcome);
    }

    private TestResult Run(TestCase test)
    {
        using var output = new MemoryStream();
        using var error = new MemoryStream();
        var result = new TestResult(test);
        try
        {
            var completion = _client.ExecuteAsync(new(test.Source, []), output, error, _cancellation.Token)
                .AsTask().GetAwaiter().GetResult();
            result.Outcome = completion.ExitCode == 0 ? TestOutcome.Passed : TestOutcome.Failed;
            result.ErrorMessage = completion switch
            {
                { ExitCode: 0 } => null,
                { ExitCode: { } exitCode } => $"The program ended with exit code {exitCode}.",
                _ => $"The program did not complete: {completion.PrimaryFailure}",
            };
        }
        catch (Exception failure)
        {
            result.Outcome = TestOutcome.Failed;
            result.ErrorMessage = failure.Message;
            result.ErrorStackTrace = failure.ToString();
        }
        result.Messages.Add(new(TestResultMessage.StandardOutCategory, Encoding.UTF8.GetString(output.ToArray())));
        result.Messages.Add(new(TestResultMessage.StandardErrorCategory, Encoding.UTF8.GetString(error.ToArray())));
        return result;
    }
}
