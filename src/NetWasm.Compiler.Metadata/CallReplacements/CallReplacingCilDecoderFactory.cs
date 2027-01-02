// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.CallReplacements;

internal sealed class CallReplacingCilDecoderFactory(
    ICilDecoderFactory decoders,
    ImmutableDictionary<CallReplacementSite, EntityKey> replacements,
    IManagedAssemblyResolver assemblies,
    IMetadataMethodReferenceResolver methods) : ICilDecoderFactory
{
    private readonly ICilDecoderFactory _decoders = decoders ?? throw new ArgumentNullException(nameof(decoders));

    public ICilDecoder Create() => new CallReplacingCilDecoder(_decoders.Create(), replacements, assemblies, methods);
}
