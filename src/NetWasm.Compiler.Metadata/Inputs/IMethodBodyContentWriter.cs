// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs;

/// <summary>Writes what a method body's fingerprint covers: its header, locals, exception regions and IL.</summary>
internal interface IMethodBodyContentWriter
{
    void Write(IBufferWriter<byte> content, MetadataReader reader, MethodBodyBlock body, IEntityFingerprinter entities);
}
