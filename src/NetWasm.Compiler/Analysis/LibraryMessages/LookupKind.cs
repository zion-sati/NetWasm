// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LibraryMessages;

// What a lookup returns: its key, the key's text in a table, or, by default, nothing known.
internal readonly record struct LookupKind(bool ReturnsKey, CliTypeIdentity? Table);
