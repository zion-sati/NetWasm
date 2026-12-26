// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TypeReach;

// A type definition by the assembly that defines it and its full name.
internal readonly record struct NamedType(AssemblyIdentity Assembly, string FullName);
