// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structured;

// A group some code refers to, and the group whose code that is: the parent it must name.
internal readonly record struct StructuredExceptionReference(StructuredExceptionGroupId Group, StructuredExceptionGroupId? Parent);
