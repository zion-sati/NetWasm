// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

// What replacing a call took: the last of the caller's instructions the inlined body covers, the store a value constructed
// in its local replaces, and the stack the body needs beyond the caller's.
internal readonly record struct CallExpansion(int ConsumedThrough, int? ReplacedStore, int Stack);
