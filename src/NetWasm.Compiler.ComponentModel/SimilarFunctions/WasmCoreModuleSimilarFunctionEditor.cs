// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

public sealed class WasmCoreModuleSimilarFunctionEditor(
    IByteFileReader reader,
    IByteFileWriter writer,
    IWasmSimilarFunctionMerger merger) : IWasmCoreModuleSimilarFunctionEditor
{
    private readonly IByteFileReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    private readonly IByteFileWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    private readonly IWasmSimilarFunctionMerger _merger = merger ?? throw new ArgumentNullException(nameof(merger));

    public int Merge(string inputPath, string outputPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        var result = _merger.Merge(_reader.Read(inputPath));
        _writer.Write(outputPath, result.Module);
        return result.Functions;
    }
}
