// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Barebones.Exceptions;

// The library's methods that count a throw and end one.
internal sealed record ThrownExceptionMethods(MethodInstanceModel Count, MethodInstanceModel Release);
