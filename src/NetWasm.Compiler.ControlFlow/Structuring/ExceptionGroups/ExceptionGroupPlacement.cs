// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// Where a group nests: the group it lies in and the scope of that group which holds it.
internal sealed record ExceptionGroupPlacement(ExceptionGroupSource Parent, ExceptionScope Scope);
