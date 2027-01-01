// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers;
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Tasks.Artifacts;

namespace NetWasm.Compiler.Tasks.JavaScriptHosts;

internal sealed class TypeNameFileWriter(IByteFileReader reader, ITypeSymbolReader symbols, IByteArtifactWriter files) : ITypeNameFileWriter
{
    // Of a type's name, namespace, full name and display text, a host's reports show the last.
    private const int DisplayText = 3;

    // The file is no part of a page, so a generic type's < and > can stay as they are.
    private static readonly JsonWriterOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly IByteFileReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    private readonly ITypeSymbolReader _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly IByteArtifactWriter _files = files ?? throw new ArgumentNullException(nameof(files));

    public void Write(string typeSymbolsPath, string outputPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(typeSymbolsPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        var types = _symbols.Read(_reader.Read(typeSymbolsPath));
        var json = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(json, Options))
        {
            writer.WriteStartObject();
            foreach (var type in types)
            {
                if (type.Strings[DisplayText] is { } name)
                    writer.WriteString(type.Id.ToString(CultureInfo.InvariantCulture), name);
            }
            writer.WriteEndObject();
        }
        _files.Write(outputPath, json.WrittenSpan.ToArray());
    }
}
