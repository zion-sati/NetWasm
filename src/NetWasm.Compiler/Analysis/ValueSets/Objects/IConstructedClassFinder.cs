// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Objects;

internal interface IConstructedClassFinder
{
    // The classes an object of which exists only once running code has made one, as far as the analysis is to use that.
    IMembership<EntityKey> Find(ReachableProgram program);
}
