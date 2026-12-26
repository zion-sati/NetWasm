// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.FieldValues;

internal interface IAlwaysSetFieldFinder
{
    // The fields no load can find before a store: they never hold the zero they start with.
    IMembership<EntityKey> Find(ReachableProgram program, IReadOnlyList<ManagedMethodBody> bodies);
}
