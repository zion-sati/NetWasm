// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

// Two things the module declares answer it. A second table is part of the feature: WebAssembly 1.0 knows one. And a tag
// means the module throws or catches, which it does with the exnref encoding: a caught exception is a reference (exnref),
// so exception handling is specified on top of reference types and no engine has it without them. A module with neither,
// such as a program without exceptions that uses function pointers, may run on an engine without the feature.
public sealed class WasmReferenceTypesReader : IWasmReferenceTypesReader
{
    private const byte TableKind = 1;

    public bool Needs(byte[] coreModule)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        var parsed = WasmMergeModule.Parse(new WasmMergeInput("core module", coreModule));
        return Count(parsed, TableKind) > 1 || Count(parsed, WasmMergeModule.TagKind) > 0;
    }

    private static int Count(WasmMergeModule parsed, byte kind) => parsed.ImportsOfKind[kind].Count + parsed.Defined(kind);
}
