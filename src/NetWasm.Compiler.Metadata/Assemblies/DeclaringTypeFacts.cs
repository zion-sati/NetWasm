// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies;

// What a method's model takes from the type that declares it.
internal readonly record struct DeclaringTypeFacts(EntityKey Key, bool IsStackTraceHidden, bool IsValueType, bool IsGeneric);
