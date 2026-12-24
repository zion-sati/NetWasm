// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.ModulePlans.ModulePlanFixtures;

namespace NetWasm.Compiler.Wasm.Tests.ModulePlans;

public sealed class CalledIntrinsicReaderTests
{
    // Only a call or a virtual call calls an intrinsic; a delegate made on one refers to it without a call.
    [Theory]
    [InlineData(CilOperation.Call, true)]
    [InlineData(CilOperation.CallVirtual, true)]
    [InlineData(CilOperation.LoadFunction, false)]
    public void ReadsTheIntrinsicsCallsName(CilOperation operation, bool called)
    {
        var read = new CalledIntrinsicReader(new FakeIntrinsics()).Read(
        [
            MethodEmission("first", 0x06000050, I(0, CilOperation.Call, new CilOperand.Entity(EntryKey)), I(1, CilOperation.Return)),
            MethodEmission("second", 0x06000051, I(0, operation, new CilOperand.Entity(StringLengthKey))),
            MethodEmission("third", 0x06000052, I(0, operation, new CilOperand.Entity(StringLengthKey))),
        ]);

        Assert.Equal(called ? [RuntimeIntrinsic.StringLength] : [], read);
    }
}
