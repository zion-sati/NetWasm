// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Inlining;
using NetWasm.Compiler.ComponentModel.Node;
using NetWasm.Compiler.ComponentModel.SimilarFunctions;
using NetWasm.Runtime.Pack.Materialization;
using NetWasm.Runtime.Pack.Planning;
using NetWasm.Runtime.Pack.Tests.TestSupport;
using NetWasm.Compiler.ComponentModel.Layout;

namespace NetWasm.Runtime.Pack.Tests.Planning;

public sealed class OptimizationModePolicyIntegrationTests
{
    // The final pass runs no Binaryen passes at O0, as at None: O0 builds for speed. Above O1 it takes the runtime to the
    // level asked for, so the runtime alone is optimized at O1.
    [Theory]
    [InlineData(RuntimeWasmOptimization.None, FinalWasmOptimization.None, null, null)]
    [InlineData(RuntimeWasmOptimization.O0, FinalWasmOptimization.O0, "-O0", null)]
    [InlineData(RuntimeWasmOptimization.O1, FinalWasmOptimization.O1, "-O1", "-O1")]
    [InlineData(RuntimeWasmOptimization.O2, FinalWasmOptimization.O2, "-O1", "-O2")]
    [InlineData(RuntimeWasmOptimization.O3, FinalWasmOptimization.O3, "-O1", "-O3")]
    [InlineData(RuntimeWasmOptimization.Os, FinalWasmOptimization.Os, "-O1", "-Os")]
    [InlineData(RuntimeWasmOptimization.Oz, FinalWasmOptimization.Oz, "-O1", "-Oz")]
    public void TheFinalPassAloneUsesTheLevelAboveO1(
        RuntimeWasmOptimization runtimeOptimization,
        FinalWasmOptimization finalOptimization,
        string? expectedRuntimeFlag,
        string? expectedFinalFlag)
    {
        using var directory = new TemporaryDirectory();
        var runtimeOutput = directory.PathTo("runtime.wasm");
        var runtimeArguments = new RuntimeOptimizationArgumentBuilder(new RuntimeOptimizationPolicyResolver()).Build(new(
            RuntimePackTestData.Target("wasm32"), runtimeOutput, runtimeOptimization));
        var input = directory.PathTo("input.wasm");
        var output = directory.PathTo("output.wasm");
        File.WriteAllBytes(input, [0, 97, 115, 109, 1, 0, 0, 0]);
        var tools = new RecordingBinaryenTools();

        new ComponentCoreModuleOptimizer(
            tools,
            new SystemFileExistence(),
            new RecordingValidator(),
            new WasmCoreModuleInlineAnnotationEditor(
                new SystemByteFileReader(), new SystemByteFileWriter(), new WasmInlineAnnotationFilter()),
            new SeparateFunctions(),
            new WasmCoreModuleLoopBranchLayoutEditor(
                new SystemByteFileReader(), new SystemByteFileWriter(), new WasmLoopBranchLayout(
                    new WasmOffsetSectionGuard(), new WasmFunctionSignatureReader(), new WasmLoopBodyLayout(new WasmLoopBodyPlanner(), new WasmLoopBodyWriter()),
                    new WasmCodeSectionRebuilder())),
            new WasmCoreModuleCommutativeOperandOrderEditor(
                new SystemByteFileReader(), new SystemByteFileWriter(), new WasmCommutativeOperandOrder()),
            new WasmCoreModuleHeldValueEditor(
                new SystemByteFileReader(), new SystemByteFileWriter(), new WasmHeldValues(
                    new WasmOffsetSectionGuard(), new WasmLinearMemoryReader(), new WasmFunctionSignatureReader(),
                    new WasmHeldValuePlanner(new WasmHeldValueEntryWriter()), new WasmCodeSectionRebuilder())),
            new WasmCoreModuleTrapBranchSplitEditor(
                new SystemByteFileReader(), new SystemByteFileWriter(), new WasmTrapBranchSplitter(
                    new WasmOffsetSectionGuard(), new WasmTrapBranchSplitPlanner(), new WasmCodeSectionRebuilder()))).Optimize(
                input,
                output,
                ComponentTarget.Wasm32Wasi02,
                finalOptimization);

        if (expectedRuntimeFlag is null)
            Assert.Empty(runtimeArguments);
        else
            Assert.Equal(expectedRuntimeFlag, Assert.Single(runtimeArguments, IsOptimizationFlag));
        if (expectedFinalFlag is null)
        {
            Assert.Empty(tools.Arguments);
            Assert.Equal(File.ReadAllBytes(input), File.ReadAllBytes(output));
            return;
        }

        Assert.Equal(expectedFinalFlag, Assert.Single(tools.Arguments, IsOptimizationFlag));
    }

    private static bool IsOptimizationFlag(string argument) =>
        argument is "-O0" or "-O1" or "-O2" or "-O3" or "-Os" or "-Oz";

    private sealed class RecordingBinaryenTools : IBinaryenToolRunner
    {
        public ImmutableArray<string> Arguments { get; private set; } = [];

        public ToolResult Run(string toolId, ImmutableArray<string> arguments)
        {
            Assert.Equal(BinaryenToolIds.WasmOpt, toolId);
            Arguments = arguments;
            var output = arguments.IndexOf("--output");
            Assert.True(output >= 0);
            File.Copy(arguments[0], arguments[output + 1]);
            return new(0, string.Empty, string.Empty);
        }
    }

    private sealed class SeparateFunctions : IWasmCoreModuleSimilarFunctionEditor
    {
        public int Merge(string inputPath, string outputPath) => throw new InvalidOperationException("No merge was asked for.");
    }

    private sealed class RecordingValidator : IWasmCoreModuleValidator
    {
        public void Validate(string path, ComponentTarget target, bool relaxedSimd = false)
        {
            Assert.True(File.Exists(path));
            Assert.Equal(ComponentTarget.Wasm32Wasi02, target);
        }
    }
}
