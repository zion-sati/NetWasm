// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

// The address of a rectangular array's element: the array's null check, the exact type check a reference element's
// address needs, then the checked address of a rank one array or of an array of rank two or more.
internal sealed class RectangularArrayElementAddressEmitter(
    IRectangularAddressSiteReader sites,
    IArrayNullCheckEmitter nullChecks,
    IElementTypeCheckEmitter typeChecks,
    IRankOneAddressEmitter rankOne,
    IMultiDimensionAddressEmitter multiDimension) : IRectangularArrayElementAddressEmitter
{
    private readonly IRectangularAddressSiteReader _sites = sites ?? throw new ArgumentNullException(nameof(sites));
    private readonly IArrayNullCheckEmitter _nullChecks = nullChecks ?? throw new ArgumentNullException(nameof(nullChecks));
    private readonly IElementTypeCheckEmitter _typeChecks = typeChecks ?? throw new ArgumentNullException(nameof(typeChecks));
    private readonly IRankOneAddressEmitter _rankOne = rankOne ?? throw new ArgumentNullException(nameof(rankOne));
    private readonly IMultiDimensionAddressEmitter _multiDimension = multiDimension ?? throw new ArgumentNullException(nameof(multiDimension));

    public void Emit(RectangularArrayElementAddressRequest request, IWasmInstructionWriter code)
    {
        ArgumentNullException.ThrowIfNull(code);
        var site = _sites.Read(request);
        _nullChecks.Emit(site, code);
        _typeChecks.Emit(site, code);
        if (site.Rank == 1)
        {
            _rankOne.Emit(site, code);
            return;
        }

        _multiDimension.Emit(site, code);
    }
}
