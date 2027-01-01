// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Tests;

public sealed class ThreadLimitedToolRunnerTests
{
    [Fact]
    public void ALimitedModuleRunsWithItsThreadCount()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, new byte[123]);
            var tools = new RecordingTools();
            var limits = new FixedLimit(4);

            var result = new ThreadLimitedToolRunner(tools, limits).Run("wasm-opt", [path, "-Oz"]);

            Assert.Equal(new ToolResult(5, "output", "error"), result);
            Assert.Equal(123, limits.Bytes);
            Assert.Equal("wasm-opt", tools.Invocation!.Executable);
            Assert.Equal([path, "-Oz"], tools.Invocation.Arguments);
            Assert.Empty(tools.Invocation.EnvironmentVariablePrefixesToRemove);
            Assert.Equal([new("BINARYEN_CORES", "4")], tools.Invocation.EnvironmentVariables);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void AModuleThatFitsRunsInTheBuildsOwnEnvironment()
    {
        var path = Path.GetTempFileName();
        try
        {
            var tools = new RecordingTools();

            new ThreadLimitedToolRunner(tools, new FixedLimit(null)).Run("wasm-opt", [path]);

            Assert.Empty(tools.Invocation!.EnvironmentVariables);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ACommandWithoutAnInputModuleRunsUnlimited()
    {
        var tools = new RecordingTools();
        var limits = new FixedLimit(1);
        var runner = new ThreadLimitedToolRunner(tools, limits);

        runner.Run("wasm-opt", ["--version"]);
        Assert.Empty(tools.Invocation!.EnvironmentVariables);
        runner.Run("wasm-opt", []);
        Assert.Empty(tools.Invocation.EnvironmentVariables);
        Assert.Null(limits.Bytes);
    }

    [Fact]
    public void MissingInputsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new ThreadLimitedToolRunner(null!, new FixedLimit(null)));
        Assert.Throws<ArgumentNullException>(() => new ThreadLimitedToolRunner(new RecordingTools(), null!));
        Assert.Throws<ArgumentNullException>(() =>
            new ThreadLimitedToolRunner(new RecordingTools(), new FixedLimit(null)).Run("wasm-opt", null!));
    }

    private sealed class FixedLimit(int? threads) : IWasmOptThreadLimitSelector
    {
        public long? Bytes { get; private set; }

        public int? SelectThreads(long moduleBytes)
        {
            Bytes = moduleBytes;
            return threads;
        }
    }

    private sealed class RecordingTools : IConfiguredExternalToolRunner
    {
        public ExternalToolInvocation? Invocation { get; private set; }

        public ToolResult Run(ExternalToolInvocation invocation)
        {
            Invocation = invocation;
            return new(5, "output", "error");
        }
    }
}
