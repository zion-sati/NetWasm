// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs;

/// <summary>Writes a signature with each type token in it replaced by the fingerprint of what the token names.</summary>
internal interface ISignatureContentWriter
{
    void Write(IBufferWriter<byte> content, SignatureForm form, BlobReader signature, IEntityFingerprinter entities);
}

internal enum SignatureForm
{
    // One that starts with a header: a field's, a method's, a property's, a body's locals or a method instantiation.
    Member,

    // A type specification's, which is a type alone.
    Type,
}
