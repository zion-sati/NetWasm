// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

// Finds whether marshalling a value of the type converts a delegate: it is one, or a struct with one in it, or an array of such.
internal interface INativeDelegateHolderFinder
{
    bool Finds(CliTypeIdentity type);
}
