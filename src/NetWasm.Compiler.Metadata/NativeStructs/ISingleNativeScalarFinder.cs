// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.NativeStructs;

// Finds the one native scalar that fills a struct, or null.
internal interface ISingleNativeScalarFinder
{
    CliTypeIdentity? Find(NativeStructLayout layout);
}
