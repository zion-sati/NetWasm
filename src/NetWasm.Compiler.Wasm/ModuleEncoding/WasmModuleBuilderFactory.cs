// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.ModuleEncoding;

internal static class WasmModuleBuilderFactory
{
    // Validates functions against the engines' limits unless another validator is given.
    public static WasmModuleBuilder Create(IWasmFunctionLimitValidator? functionLimits = null)
    {
        var unsigned = new UnsignedLeb128Encoder();
        var signed = new SignedLeb128Encoder();
        var signed64 = new SignedLeb12864Encoder();
        var scanner = new WasmIndexOperandScanner();
        var graphs = new InliningGraphReader(scanner);
        var counter = new WasmInstructionCounter();
        var loops = new WasmLoopCounter();
        var regions = new WasmProtectedRegionScanner();
        var throwPaths = new WasmThrowPathCallScanner();
        var instructionEncoders = new WasmInstructionEncoderRegistry(
        [
            new(
                WasmInstructionOperandShape.None,
                new NoOperandInstructionEncoder()),
            new(
                WasmInstructionOperandShape.SignedLeb128,
                new SignedLeb128InstructionEncoder(signed)),
            new(
                WasmInstructionOperandShape.SignedLeb12864,
                new SignedLeb12864InstructionEncoder(signed64)),
        ]);
        return new WasmModuleBuilder(
            new ModuleEncoder(
                unsigned,
                new UnsignedLeb12864Encoder(),
                signed,
                signed64,
                new Utf8StringEncoder(unsigned),
                new WasmSectionWriter(unsigned),
                static buffer => new WasmBinaryWriter(buffer),
                static buffer => new WasmBinarySnapshotReader(buffer),
                output => new WasmInstructionWriter(output, instructionEncoders),
                new LoopCalleeInliningWriter(
                    new CopiedCallInliningWriter(
                        new ProtectedRegionInliningWriter(
                            new LoopNestInliningLimitWriter(
                                new SingleCallerInliningLimitWriter(
                                    new FunctionInlineAnnotationWriter(
                                        unsigned,
                                        new Utf8StringEncoder(unsigned),
                                        new WasmSectionWriter(unsigned),
                                        static buffer => new WasmBinaryWriter(buffer),
                                        static buffer => new WasmBinarySnapshotReader(buffer)),
                                    graphs),
                                graphs,
                                counter,
                                loops,
                                throwPaths),
                            graphs,
                            regions),
                        scanner,
                        counter),
                    graphs,
                    scanner,
                    counter,
                    loops,
                    regions,
                    throwPaths),
                functionLimits ?? new WasmFunctionLimitValidator(new())));
    }
}
