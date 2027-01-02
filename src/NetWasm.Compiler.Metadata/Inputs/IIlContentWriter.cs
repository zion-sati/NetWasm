// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs;

/// <summary>Writes a body's IL with each token replaced by what it names, and each string literal by its text.</summary>
internal interface IIlContentWriter
{
    void Write(IBufferWriter<byte> content, MetadataReader reader, byte[] il, IEntityFingerprinter entities);
}
