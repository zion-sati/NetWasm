// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ComponentModel.Layout;

public sealed class WasmCoreModuleCommutativeOperandOrderEditor(
    IByteFileReader reader,
    IByteFileWriter writer,
    IWasmCommutativeOperandOrder order) : IWasmCoreModuleCommutativeOperandOrderEditor
{
    private readonly IByteFileReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    private readonly IByteFileWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    private readonly IWasmCommutativeOperandOrder _order = order ?? throw new ArgumentNullException(nameof(order));

    public int Order(string inputPath, string outputPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        var result = _order.Order(_reader.Read(inputPath));
        _writer.Write(outputPath, result.Module);
        return result.Swapped;
    }
}
