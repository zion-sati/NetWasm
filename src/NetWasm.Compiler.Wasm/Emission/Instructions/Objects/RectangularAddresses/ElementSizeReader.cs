// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;

internal sealed class ElementSizeReader(ITargetLayout layouts, IValueLayoutProvider values) : IElementSizeReader
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IValueLayoutProvider _values = values ?? throw new ArgumentNullException(nameof(values));

    public int Read(CliTypeIdentity elementType) =>
        elementType.StackKind == CliValueKind.ManagedReference
            ? _layouts.Target.ObjectReferenceSize
            : _values.GetValueLayout(elementType).Size;
}
