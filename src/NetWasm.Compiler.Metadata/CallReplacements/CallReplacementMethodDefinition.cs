// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.CallReplacements;

// A method a replacement names, in the loaded assembly that defines it.
internal readonly record struct CallReplacementMethodDefinition(ManagedAssembly Assembly, MethodDefinitionHandle Handle);
