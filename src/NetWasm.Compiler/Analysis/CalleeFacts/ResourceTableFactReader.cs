// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.LibraryMessages;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

// The table a lookup that calls the method reads (ResourceTableLookupReader).
internal sealed class ResourceTableFactReader(IResourceManagerTableReader tables) : ICalleeFactReader
{
    private readonly IResourceManagerTableReader _tables = tables ?? throw new ArgumentNullException(nameof(tables));

    public string? Read(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return method.Definition.Signature.ParameterSignatureTypes.IsEmpty ? _tables.Read(method)?.CanonicalName : null;
    }
}
