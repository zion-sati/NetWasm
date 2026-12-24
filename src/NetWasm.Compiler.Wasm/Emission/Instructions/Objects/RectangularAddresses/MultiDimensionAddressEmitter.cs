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

internal sealed class MultiDimensionAddressEmitter(
    IRectangularShapeReader shapes,
    IEvaluationStackLocalReader locals,
    IDimensionIndexNormalizer normalizer,
    IDimensionBoundsCheckEmitter bounds,
    IRowMajorOffsetEmitter rowMajor,
    IArrayDataPointerEmitter data,
    IElementSizeReader sizes,
    IScaledOffsetEmitter offsets) : IMultiDimensionAddressEmitter
{
    private readonly IRectangularShapeReader _shapes = shapes ?? throw new ArgumentNullException(nameof(shapes));
    private readonly IEvaluationStackLocalReader _locals = locals ?? throw new ArgumentNullException(nameof(locals));
    private readonly IDimensionIndexNormalizer _normalizer = normalizer ?? throw new ArgumentNullException(nameof(normalizer));
    private readonly IDimensionBoundsCheckEmitter _bounds = bounds ?? throw new ArgumentNullException(nameof(bounds));
    private readonly IRowMajorOffsetEmitter _rowMajor = rowMajor ?? throw new ArgumentNullException(nameof(rowMajor));
    private readonly IArrayDataPointerEmitter _data = data ?? throw new ArgumentNullException(nameof(data));
    private readonly IElementSizeReader _sizes = sizes ?? throw new ArgumentNullException(nameof(sizes));
    private readonly IScaledOffsetEmitter _offsets = offsets ?? throw new ArgumentNullException(nameof(offsets));

    public void Emit(RectangularAddressSite site, IWasmInstructionWriter code)
    {
        var context = site.Instruction.Context;
        var access = _shapes.Read(site);
        var accumulator = context.NumericTemporaryI4;
        for (var dimension = 0; dimension < site.Rank; dimension++)
        {
            var indexLocal = _locals.Read(context, site.ArraySlot + dimension + 1, CliValueKind.I4);
            _normalizer.Emit(site, access, indexLocal, dimension, code);
            _bounds.Emit(site, access, indexLocal, dimension, code);
            _rowMajor.Emit(site, access, accumulator, indexLocal, dimension, code);
        }

        if (access.Snapshot is { } snapshot)
        {
            AddressCode.Get(code, snapshot.Data);
        }
        else
        {
            _data.Emit(code, site.ArrayLocal);
        }
        _offsets.Emit(code, accumulator, _sizes.Read(site.ElementType));
    }
}
