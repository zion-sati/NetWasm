// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ControlFlow.Structured;

// A layout of a method that does not run its blocks as its control flow graph does. The layout is at fault, not the
// method: another layout may keep the graph (DispatchedLayoutFallbackBuilder).
internal sealed class StructuredMethodValidationException(
    InvalidOperationException innerException) :
    Exception($"The structured method failed validation: {innerException.Message}", innerException);
