// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

internal interface IConstantArgumentSpecializer
{
    // The method with what its callers pass folded in, or null when nothing changes.
    ConstantSpecialization? Specialize(ManagedMethodBody method, HashSet<ScalarConstant>?[] inputs);
}
