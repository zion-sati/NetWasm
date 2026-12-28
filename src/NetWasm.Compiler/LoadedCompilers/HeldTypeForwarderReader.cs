// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>Gives equal type forwarders as the same object, so that each held assembly need not compare them.</summary>
internal sealed class HeldTypeForwarderReader(ITypeForwarderReader files, HeldAssemblies last, HeldAssemblies next) : ITypeForwarderReader
{
    private readonly ITypeForwarderReader _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly HeldAssemblies _last = last ?? throw new ArgumentNullException(nameof(last));
    private readonly HeldAssemblies _next = next ?? throw new ArgumentNullException(nameof(next));

    public ImmutableDictionary<(AssemblyIdentity Assembly, string FullName), AssemblyIdentity> Read(
        IEnumerable<string> paths, ImmutableDictionary<string, string>? referenceAssemblyAliases = null, IEnumerable<string>? metadataReferencePaths = null)
    {
        var read = _files.Read(paths, referenceAssemblyAliases, metadataReferencePaths);
        return _next.TypeForwarders = _last.TypeForwarders is { } held && held.Count == read.Count &&
            read.All(forwarder => held.TryGetValue(forwarder.Key, out var found) && found == forwarder.Value) ? held : read;
    }
}
