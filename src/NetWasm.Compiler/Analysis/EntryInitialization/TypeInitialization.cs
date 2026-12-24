// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.EntryInitialization;

// When a type's initializer runs.
internal enum TypeInitialization
{
    // The type has no initializer.
    None,
    // At or before the first access to a static field (BeforeFieldInit).
    OnAccess,
    // At the first access to a static field, or the first call of a static method or constructor.
    Precise,
}
