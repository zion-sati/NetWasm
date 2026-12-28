// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

internal interface ICleanupExitReader
{
    // The numbers the field can hold when the method, run on an object of the class, returns or throws, with null for one
    // that nothing says; or null for a method that is not followed.
    IReadOnlySet<int?>? Read(MethodInstanceModel method, CliTypeIdentity type, EntityKey field);
}
