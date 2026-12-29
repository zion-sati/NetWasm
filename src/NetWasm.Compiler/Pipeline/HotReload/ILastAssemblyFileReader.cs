// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface ILastAssemblyFileReader
{
    // The bytes of the last compile's file of an assembly, which has this fingerprint, or null when nobody has them any more.
    ImmutableArray<byte>? Read(string assembly, InputFingerprint content);
}
