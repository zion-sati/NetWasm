// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface ICachedDelegateNestReader
{
    // What the nest of types that alone can name the field does with its fields, or null when code outside one nest can
    // name it, an accessor reaches it, or a body of the nest cannot be read.
    CachedDelegateNest? Read(EntityKey field);
}
