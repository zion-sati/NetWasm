// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results;
using static NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling.SignatureTypes;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling.Arguments;

public sealed class StructArgumentPlannerTests
{
    private static StructArgumentPlanner Planner(INativeStructCopier? copier) =>
        new StructArgumentPlanner(new NativeStructCopierResolver(new Copiers(copier), ConversionStubs.Members()));

    [Fact]
    public void OnlyAStructTheDeclarationLoweredPassesAsItsCopy()
    {
        Assert.NotNull(Planner(new EmptyCopier()).Plan(Argument(PairType, native: NativeIntType)));
        Assert.NotNull(Planner(new EmptyCopier()).Plan(Argument(Ref(PairType), native: NativeIntType)));
        Assert.Null(Planner(null).Plan(Argument(PairType)));
        Assert.Null(Planner(null).Plan(Argument(Int32Type, native: NativeIntType)));
    }

    [Fact]
    public void AStructWithoutANativeLayoutFailsTheBuild() =>
        Rejects("must lay out natively", () => Planner(null).Plan(Argument(PairType, native: NativeIntType)));
}
