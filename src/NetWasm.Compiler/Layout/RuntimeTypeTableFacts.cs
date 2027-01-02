// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;

namespace NetWasm.Compiler.Layout;

// What a program can ask of its types, which decides what its table says of each and which types it has besides those its code names.
internal sealed record RuntimeTypeTableFacts(bool Types, bool Attributes, RuntimeTypeFactReads Reads);
