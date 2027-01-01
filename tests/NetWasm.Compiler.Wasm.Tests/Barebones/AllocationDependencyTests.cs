// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Barebones;

using static EmitterTestSupport;

public sealed class AllocationDependencyTests
{
    [Fact]
    public void EachAllocationEmitterNeedsWhatItCalls()
    {
        var layouts = new RecordingLayoutProvider();
        Assert.Throws<ArgumentNullException>("addresses", () => new AllocationFailureCheckEmitter(null!, new ImplicitExceptionEmitter(layouts)));
        Assert.Throws<ArgumentNullException>("exceptions", () => new AllocationFailureCheckEmitter(CreateAddressInstructions(layouts), null!));
        Assert.Throws<ArgumentNullException>("runtimeImports", () => new ArrayAllocationCallEmitter(null!));
    }

    // A store's test compares with this list, so a unit compiled with another one is compiled again.
    [Fact]
    public void AUnitDependsOnWhatEachArrayHolds()
    {
        var listed = Of(5, 8);

        Assert.Equal(listed, Of(5, 8));
        Assert.NotEqual(listed, Of(5, 9));
        Assert.NotEqual(listed, Of(6, 8));

        static UnitAnswer Of(int elementType, int last) => UnitTargetFingerprint.Of(CreateInstructionModuleTarget() with
        {
            ArrayStores = [new(Type(elementType), [new(Type(7), Type(last), IsOneType: false)])],
        });

        static ProgramNumber Type(int number) => new(ProgramNumberKind.Type, number);
    }
}
