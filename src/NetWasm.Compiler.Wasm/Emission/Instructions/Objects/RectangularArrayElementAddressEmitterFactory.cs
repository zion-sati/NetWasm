// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;
using NetWasm.Compiler.Wasm.Emission.Support;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

internal static class RectangularArrayElementAddressEmitterFactory
{
    public static RectangularArrayElementAddressEmitter Create(
        ITargetLayout layouts,
        IRuntimeObjectLayout objects,
        IRectangularArrayLayoutProvider rectangularLayouts,
        IAddressInstructionEmitter addresses,
        IValueLayoutProvider values,
        ITypeLayoutProvider typeLayouts,
        IImplicitExceptionEmitter exceptions,
        IRuntimeImportResolver runtimeImports)
    {
        var locals = new EvaluationStackLocalReader(layouts);
        var throws = new ConditionalExceptionEmitter(exceptions);
        var data = new ArrayDataPointerEmitter(layouts, objects);
        var sizes = new ElementSizeReader(layouts, values);
        var offsets = new ScaledOffsetEmitter(layouts, addresses);
        var lengths = new DimensionLengthEmitter(layouts);
        return new(
            new RectangularAddressSiteReader(locals, new BoundsProofReader()),
            new ArrayNullCheckEmitter(addresses, throws),
            new ElementTypeCheckEmitter(typeLayouts, new ReadonlyPrefixReader(), throws),
            new RankOneAddressEmitter(locals, new RankOneIndexNormalizer(runtimeImports), objects, throws, data, sizes, offsets),
            new MultiDimensionAddressEmitter(
                new RectangularShapeReader(rectangularLayouts),
                locals,
                new DimensionIndexNormalizer(layouts),
                new DimensionBoundsCheckEmitter(lengths, throws),
                new RowMajorOffsetEmitter(lengths),
                data,
                sizes,
                offsets));
    }
}
