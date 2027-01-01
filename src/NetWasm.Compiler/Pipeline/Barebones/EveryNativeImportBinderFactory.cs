// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Pipeline.Barebones;

// Every import binds: the barebones checker reports each one that no library answers.
internal sealed class EveryNativeImportBinderFactory(INativeImportBinderFactory binders) : INativeImportBinderFactory
{
    private readonly INativeImportBinderFactory _binders = binders ?? throw new ArgumentNullException(nameof(binders));

    public INativeImportBinder Create(IEnumerable<string>? linkedLibraries) => _binders.Create(null);
}
