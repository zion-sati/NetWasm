// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Metadata.NativeStubs;

// An assembly's P/Invokes, and those of them that call a C variadic function, by method token.
internal sealed record NativeImportDeclarations(IReadOnlyDictionary<int, NativeImportDeclaration> Imports,
    IReadOnlyDictionary<int, NativeVariadicCall> VariadicCalls);
