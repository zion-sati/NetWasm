// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.RareBlocks;

// `local = variable.field`: a field of a struct local or of a local's object, or of a struct in it, read into
// a local of its own.
internal sealed record LocalFieldLoad(int Variable, int Local, ImmutableArray<CilInstruction> Code);
