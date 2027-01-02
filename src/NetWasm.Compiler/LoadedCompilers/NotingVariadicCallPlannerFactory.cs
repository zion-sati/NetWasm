// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class NotingVariadicCallPlannerFactory : INotingVariadicCallPlannerFactory
{
    public NotingVariadicCallPlanner Create(INativeVariadicCallPlanner planner) => new(planner);
}
