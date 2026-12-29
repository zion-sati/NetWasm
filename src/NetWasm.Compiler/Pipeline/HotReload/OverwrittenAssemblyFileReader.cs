// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.HotReload;

// The build has written the edited assembly over the last one's file before a compiler starts for it.
internal sealed class OverwrittenAssemblyFileReader : ILastAssemblyFileReader
{
    public ImmutableArray<byte>? Read(string assembly, InputFingerprint content) => null;
}
