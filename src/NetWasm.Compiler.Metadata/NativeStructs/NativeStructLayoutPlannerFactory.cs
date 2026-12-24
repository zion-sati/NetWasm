// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.NativeStructs;

internal sealed class NativeStructLayoutPlannerFactory : INativeStructLayoutPlannerFactory
{
    public INativeStructLayoutPlanner Create(INativeStructSource structs) =>
        new NativeStructLayoutPlanner(NativeStructTypePlannerFactory.Create(structs, new NoBaseTypes()));
}
