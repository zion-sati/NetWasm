// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Constants.SpanParameters;

// What the field loads after a span parameter's address read: the positions of the _length load, if one of them is, and
// of the instruction that pushes the address it alone takes (the ldarga, or the copy's dup), and whether they are the only reads of the address (one field load, or the scalarized copy of both fields).
internal readonly record struct SpanFieldReads(int? LengthLoad, int? LengthAddress, bool OnlyReads);
