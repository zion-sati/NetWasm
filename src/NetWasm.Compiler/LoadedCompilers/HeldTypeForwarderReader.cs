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
internal sealed class HeldTypeForwarderReader(ITypeForwarderReader files, HeldAssemblies held) : ITypeForwarderReader
{
    private readonly ITypeForwarderReader _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly HeldAssemblies _held = held ?? throw new ArgumentNullException(nameof(held));

    public ImmutableDictionary<(AssemblyIdentity Assembly, string FullName), AssemblyIdentity> Read(
        IEnumerable<string> paths, ImmutableDictionary<string, string>? referenceAssemblyAliases = null, IEnumerable<string>? metadataReferencePaths = null)
    {
        var read = _files.Read(paths, referenceAssemblyAliases, metadataReferencePaths);
        if (_held.TypeForwarders is { } last && last.Count == read.Count &&
            read.All(forwarder => last.TryGetValue(forwarder.Key, out var found) && found == forwarder.Value)) return last;
        return _held.TypeForwarders = read;
    }
}
