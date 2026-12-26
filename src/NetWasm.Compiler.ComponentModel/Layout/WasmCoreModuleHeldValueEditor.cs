// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ComponentModel.Layout;

public sealed class WasmCoreModuleHeldValueEditor(
    IByteFileReader reader,
    IByteFileWriter writer,
    IWasmHeldValues values) : IWasmCoreModuleHeldValueEditor
{
    private readonly IByteFileReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    private readonly IByteFileWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    private readonly IWasmHeldValues _values = values ?? throw new ArgumentNullException(nameof(values));

    public int Hold(string inputPath, string outputPath, bool keepsTraps)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        var result = _values.Hold(_reader.Read(inputPath), keepsTraps);
        _writer.Write(outputPath, result.Module);
        return result.Held;
    }
}
