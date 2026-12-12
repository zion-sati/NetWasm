// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Outlining;

// Makes the suspension paths' selector (SuspendPathRegionSelector) of a module that defines the core library's
// RuntimeAsync.SuspendPath, with the marker's index and the bytes of a call of it. The lowering writes the marker only
// when suspension paths move, and reachability then keeps the marker's function, so a module without it has no paths.
internal sealed class SuspendPathRegionSelectorFactory(
    IMethodRepository methods,
    ITypeRepository types,
    IUnsignedLeb128Encoder indices) : IWasmOutlineRegionSelectorProvider
{
    private const byte Call = 0x10;

    private const string MarkerType = "System.Runtime.CompilerServices.RuntimeAsync";
    private const string MarkerName = "SuspendPath";

    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IUnsignedLeb128Encoder _indices = indices ?? throw new ArgumentNullException(nameof(indices));

    public IWasmOutlineRegionSelector? Create(IReadOnlyList<WasmFunctionDefinition> functions, int importedFunctionCount)
    {
        ArgumentNullException.ThrowIfNull(functions);
        for (var index = 0; index < functions.Count; index++)
        {
            if (functions[index].Method is { } key && IsMarker(_methods.GetMethod(key)))
            {
                var marker = (uint)(importedFunctionCount + index);
                return new SuspendPathRegionSelector(marker, CallOf(marker));
            }
        }
        return null;
    }

    // The bytes of a call of the function: what a body that calls it holds.
    private byte[] CallOf(uint function)
    {
        var bytes = new WasmBinaryBuffer();
        var writer = new WasmBinaryWriter(bytes);
        writer.Write([Call]);
        _indices.Encode(writer, function);
        return bytes.Snapshot();
    }

    private bool IsMarker(MethodDefinitionModel method) =>
        method.Name == MarkerName &&
        method.IsStatic &&
        method.Signature.ParameterTypes.IsEmpty &&
        _types.GetTypeDefinition(method.DeclaringType).FullName == MarkerType;
}
