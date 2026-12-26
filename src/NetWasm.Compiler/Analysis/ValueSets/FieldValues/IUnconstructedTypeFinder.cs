// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.FieldValues;

internal interface IUnconstructedTypeFinder
{
    // The types an object can have the fields of without the run of a constructor that ended.
    IReadOnlySet<EntityKey> Find(ReachableProgram program);
}
