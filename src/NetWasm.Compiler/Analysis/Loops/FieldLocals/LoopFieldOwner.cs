// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// A local whose struct or object has fields a loop may keep in locals, and the loops that find it there.
internal readonly record struct LoopFieldOwner(int Local, CliTypeIdentity Type, ImmutableArray<RoslynLoop> Loops);
