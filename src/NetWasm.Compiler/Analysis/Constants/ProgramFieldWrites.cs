// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// The writes a settled program's unwritten-field folds folded by: the fields (static and instance) reachable code
// writes, outside which the static fold read a static field's loads as its default, and the instance fields' writes told
// apart by instantiation, outside which the instance fold read a class's field as its default.
internal sealed record ProgramFieldWrites(ImmutableHashSet<EntityKey> Written, InstantiationFieldWrites Instances);
