// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ComponentModel.Tests;

public sealed class WasmOptToolRunnerFactoryTests
{
    private const string Variable = "BINARYEN_CORES";

    // A thread count in the environment is the user's own choice, which wasm-opt reads itself.
    [Theory]
    [InlineData(null, true)]
    [InlineData("12", false)]
    public void TheBuildsMaximumHoldsUnlessTheEnvironmentNamesACount(string? configured, bool limited)
    {
        var (before, module) = (Environment.GetEnvironmentVariable(Variable), Path.GetTempFileName());
        try
        {
            Environment.SetEnvironmentVariable(Variable, configured);
            var tools = new RecordingTools();

            var result = WasmOptToolRunnerFactory.Create(tools, 1, new NoReports()).Run("wasm-opt", [module, "-Oz"]);

            Assert.Equal(new ToolResult(5, "output", "error"), result);
            Assert.Equal("wasm-opt", tools.Invocation!.Executable);
            Assert.Equal([module, "-Oz"], tools.Invocation.Arguments);
            // On a machine with one core there is nothing to limit.
            ImmutableArray<ExternalToolEnvironmentVariable> one = limited && Environment.ProcessorCount > 1 ? [new(Variable, "1")] : [];
            Assert.Equal(one, tools.Invocation.EnvironmentVariables);
        }
        finally
        {
            Environment.SetEnvironmentVariable(Variable, before);
            File.Delete(module);
        }
    }

    private sealed class NoReports : IWasmOptThreadLimitReporter
    {
        public void Report(int threads, int unlimitedThreads) =>
            throw new InvalidOperationException("An empty module fits whatever memory the machine has.");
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
