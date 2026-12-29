// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.LoadedCompilers;

// The loaded compiler has read the last compile's assemblies.
internal sealed class HeldAssemblyFileReader(HeldAssemblies last) : ILastAssemblyFileReader
{
    private readonly HeldAssemblies _last = last ?? throw new ArgumentNullException(nameof(last));

    public ImmutableArray<byte>? Read(string assembly, InputFingerprint content)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        // Those held may be of a compile before the last one.
        return _last.ByPath.Values.Select(static held => held.Assembly).FirstOrDefault(held => held.Identity.Name == assembly && ContentFingerprint.Of(held.Image) == content)?.Bytes;
    }
}
