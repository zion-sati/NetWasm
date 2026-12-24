// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExactArrayStores;

public interface IExactElementTypeProver
{
    // Whether the type is a single-dimensional array of strings or of a sealed class, whose elements' static type is
    // therefore their actual one. The sealed classes already resolved are kept in the given cache.
    bool Prove(CliTypeIdentity type, Dictionary<CliTypeIdentity, bool> sealedClasses);
}
