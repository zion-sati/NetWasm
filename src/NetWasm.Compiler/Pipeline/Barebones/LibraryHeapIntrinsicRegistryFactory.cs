// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Barebones;

// NativeMemory's Alloc and Free are code of a barebones library's own, which calls malloc and free. No runtime does them.
internal sealed class LibraryHeapIntrinsicRegistryFactory(IRuntimeIntrinsicRegistryFactory intrinsics) : IRuntimeIntrinsicRegistryFactory
{
    private const string NativeMemory = "System.Runtime.InteropServices.NativeMemory";

    private readonly IRuntimeIntrinsicRegistryFactory _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public IRuntimeIntrinsicRegistry Create(ISymbolFormatter symbols, IEnumerable<MethodDefinitionModel> methods, bool relaxedSimd)
    {
        ArgumentNullException.ThrowIfNull(symbols);
        ArgumentNullException.ThrowIfNull(methods);
        return _intrinsics.Create(symbols,
            methods.Where(method => !method.HasBody || symbols.Format(method.DeclaringType) != NativeMemory), relaxedSimd);
    }
}
