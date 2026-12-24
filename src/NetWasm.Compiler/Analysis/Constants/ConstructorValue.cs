// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Constants;

// What a stack value or local of a constructor is known to hold: not its object, its object, or its object on some
// edge.
internal enum ConstructorValue : byte
{
    Other,
    This,
    MaybeThis,
}
