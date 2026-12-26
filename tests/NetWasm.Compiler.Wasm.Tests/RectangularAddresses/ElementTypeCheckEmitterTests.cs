// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.TestInfrastructure;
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

// The address of a reference element, which a caller may write through, first checks the array is exactly the static type,
// unless the address is readonly.
public sealed class ElementTypeCheckEmitterTests
{
    private static readonly CliTypeIdentity ReferenceArray = CliTypeIdentity.Array(ReferenceType, 1);

    private readonly MarkingThrows _throws = new();
    private readonly RecordingLayoutProvider _layouts = new()
    {
        TypeIds = new Dictionary<string, int> { [ReferenceArray.CanonicalName] = 77 },
    };

    [Fact]
    public void ThrowsArrayTypeMismatchWhenTheArrayIsNotExactlyTheStaticType()
    {
        var request = Request(CilOperation.LoadRectangularArrayElementAddress, ReferenceType, rank: 1);

        Check(request, isReadonly: false);

        Assert.Equal(
            [
                Get(10),
                Memory(WasmOpcodes.I32Load, 2, 0),
                WasmInstruction.Constant(Numbers.Type(77), wide: false),
                Op(WasmOpcodes.I32Equal),
                Op(WasmOpcodes.I32EqualZero),
                Throw(ManagedExceptionKind.ArrayTypeMismatch),
            ],
            Written(request));
        Assert.Equal([(ManagedExceptionKind.ArrayTypeMismatch, OptionalFunctionIndex.At(7))], _throws.Thrown);
    }

    [Fact]
    public void ChecksNothingForAReadonlyAddress()
    {
        var request = Request(CilOperation.LoadRectangularArrayElementAddress, ReferenceType, rank: 1);

        Check(request, isReadonly: true);

        Assert.Empty(Written(request));
    }

    [Fact]
    public void ChecksNothingForAValueElement()
    {
        var request = Request(CilOperation.LoadRectangularArrayElementAddress, Int32Type, rank: 1);

        Check(request, isReadonly: false);

        Assert.Empty(Written(request));
    }

    [Fact]
    public void ChecksNothingForAnElementLoad()
    {
        var request = Request(CilOperation.LoadRectangularArrayElement, ReferenceType, rank: 1);

        Check(request, isReadonly: false);

        Assert.Empty(Written(request));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new ElementTypeCheckEmitter(null!, new FakePrefixes(false), _throws));
        Assert.Throws<ArgumentNullException>(() => new ElementTypeCheckEmitter(_layouts, null!, _throws));
        Assert.Throws<ArgumentNullException>(() => new ElementTypeCheckEmitter(_layouts, new FakePrefixes(false), null!));
    }

    private void Check(InstructionEmissionRequest request, bool isReadonly) =>
        new ElementTypeCheckEmitter(_layouts, new FakePrefixes(isReadonly), _throws).Emit(Site(request), GetCodeWriter(request));
}
