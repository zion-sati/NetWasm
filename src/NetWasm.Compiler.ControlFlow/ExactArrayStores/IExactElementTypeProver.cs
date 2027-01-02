// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExactArrayStores;

public interface IExactElementTypeProver
{
    // Whether the type is a single-dimensional array of a type every object of which has exactly that type, as string and a
    // sealed class are; so an array of it is one of no other. The answers for element types are kept in the given cache.
    bool Prove(CliTypeIdentity type, Dictionary<CliTypeIdentity, bool> soleElements);
}
