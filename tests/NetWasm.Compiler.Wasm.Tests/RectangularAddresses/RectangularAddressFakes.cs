// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.RectangularAddresses.RectangularAddressFixtures;

namespace NetWasm.Compiler.Wasm.Tests.RectangularAddresses;

// What the actors' tests stand in for their collaborators: each writes a marker instruction, so a test reads the order the
// actor called them in, and records what it was asked.
internal sealed class FakeLocals : IEvaluationStackLocalReader
{
    public List<(int Slot, CliValueKind Type)> Reads { get; } = [];

    public int Read(MethodEmissionContext context, int slot, CliValueKind type)
    {
        Reads.Add((slot, type));
        return 100 + slot;
    }
}

internal sealed class FakeProofs(ArrayBoundsProof? proof) : IBoundsProofReader
{
    public int Reads { get; private set; }

    public ArrayBoundsProof? Read(InstructionEmissionRequest request)
    {
        Reads++;
        return proof;
    }
}

internal sealed class FakeSites(RectangularAddressSite site) : IRectangularAddressSiteReader
{
    public List<RectangularArrayElementAddressRequest> Requests { get; } = [];

    public RectangularAddressSite Read(RectangularArrayElementAddressRequest request)
    {
        Requests.Add(request);
        return site;
    }
}

internal sealed class MarkingThrows : IConditionalExceptionEmitter
{
    public List<(ManagedExceptionKind Kind, OptionalFunctionIndex Function)> Thrown { get; } = [];

    public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunction)
    {
        Thrown.Add((kind, throwFunction));
        code.Write(Throw(kind));
    }
}

// An implicit exception emitter that writes a marker for the kind it is asked to throw.
internal sealed class MarkingExceptions : IImplicitExceptionEmitter
{
    public List<(ManagedExceptionKind Kind, OptionalFunctionIndex Function)> Thrown { get; } = [];

    public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunctionIndex)
    {
        Thrown.Add((kind, throwFunctionIndex));
        code.Write(Throw(kind));
    }
}

internal sealed class MarkingAddresses : IAddressInstructionEmitter
{
    public void Emit(IWasmInstructionWriter code, ProgramNumber address) => Emit(code, address.Value + address.Offset);

    public void Emit(IWasmInstructionWriter code, int constant) => code.Write(I32(constant));

    public void Emit(IWasmInstructionWriter code, AddressOperation operation) => code.Write(Address(operation));
}

// One marker per call, whichever of the site emitters it stands in for.
internal sealed class MarkingSiteEmitter(int marker) :
    IArrayNullCheckEmitter, IElementTypeCheckEmitter, IRankOneAddressEmitter, IMultiDimensionAddressEmitter
{
    public List<RectangularAddressSite> Sites { get; } = [];

    public void Emit(RectangularAddressSite site, IWasmInstructionWriter code)
    {
        Sites.Add(site);
        code.Write(I32(marker));
    }
}

internal sealed class FakePrefixes(bool isReadonly) : IReadonlyPrefixReader
{
    public bool Read(InstructionEmissionRequest request) => isReadonly;
}

internal sealed class FakeSizes(int size) : IElementSizeReader
{
    public List<CliTypeIdentity> Reads { get; } = [];

    public int Read(CliTypeIdentity elementType)
    {
        Reads.Add(elementType);
        return size;
    }
}

internal sealed class MarkingData(int marker) : IArrayDataPointerEmitter
{
    public List<int> ArrayLocals { get; } = [];

    public void Emit(IWasmInstructionWriter code, int arrayLocal)
    {
        ArrayLocals.Add(arrayLocal);
        code.Write(I32(marker));
    }
}

internal sealed class MarkingOffsets(int marker) : IScaledOffsetEmitter
{
    public List<(int OffsetLocal, int Size)> Offsets { get; } = [];

    public void Emit(IWasmInstructionWriter code, int offsetLocal, int elementSize)
    {
        Offsets.Add((offsetLocal, elementSize));
        code.Write(I32(marker));
    }
}

internal sealed class MarkingRankOneNormalizer(int marker) : IRankOneIndexNormalizer
{
    public List<(int ArrayLocal, int IndexLocal)> Normalized { get; } = [];

    public void Emit(IWasmInstructionWriter code, int arrayLocal, int indexLocal)
    {
        Normalized.Add((arrayLocal, indexLocal));
        code.Write(I32(marker));
    }
}

internal sealed class FakeShapes(RectangularShapeAccess access) : IRectangularShapeReader
{
    public List<RectangularAddressSite> Sites { get; } = [];

    public RectangularShapeAccess Read(RectangularAddressSite site)
    {
        Sites.Add(site);
        return access;
    }
}

// A marker of the base plus the dimension, whichever of the per-dimension index emitters it stands in for.
internal sealed class MarkingDimensionEmitter(int markerBase) : IDimensionIndexNormalizer, IDimensionBoundsCheckEmitter
{
    public List<(int IndexLocal, int Dimension)> Emitted { get; } = [];

    public void Emit(RectangularAddressSite site, RectangularShapeAccess access, int indexLocal, int dimension, IWasmInstructionWriter code)
    {
        Emitted.Add((indexLocal, dimension));
        code.Write(I32(markerBase + dimension));
    }
}

internal sealed class MarkingLengths(int markerBase) : IDimensionLengthEmitter
{
    public List<int> Dimensions { get; } = [];

    public void Emit(RectangularAddressSite site, RectangularShapeAccess access, int dimension, IWasmInstructionWriter code)
    {
        Dimensions.Add(dimension);
        code.Write(I32(markerBase + dimension));
    }
}

internal sealed class MarkingRowMajor(int markerBase) : IRowMajorOffsetEmitter
{
    public List<(int Accumulator, int IndexLocal, int Dimension)> Emitted { get; } = [];

    public void Emit(RectangularAddressSite site, RectangularShapeAccess access, int accumulator, int indexLocal, int dimension, IWasmInstructionWriter code)
    {
        Emitted.Add((accumulator, indexLocal, dimension));
        code.Write(I32(markerBase + dimension));
    }
}

internal sealed class FakeImports(int index) : IRuntimeImportResolver
{
    public List<RuntimeImportSymbol> Symbols { get; } = [];

    public int Resolve(RuntimeImportSymbol symbol)
    {
        Symbols.Add(symbol);
        return index;
    }

    public int Resolve(RuntimeImportSymbol symbol, WasmModuleProfile profile) => Resolve(symbol);

    public ImmutableArray<WasmFunctionImport> Resolve(WasmModuleProfile profile) => [];
}
