// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ArgumentTypeReaderTests;
using static NetWasm.Compiler.Tests.Analysis.Arrays.ElementRangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// The type each argument has for the receiver flow: as declared, except a struct method's this, which has none. A
// class's this keeps its class, and an address passed as a parameter keeps its type, of a struct or not.
public sealed class ReceiverFlowArgumentTypeReaderTests
{
    private static readonly ReceiverFlowArgumentTypeReader Reader = new(new ArgumentTypeReader());

    [Fact]
    public void AStructMethodsThisHasNoTypeAndItsParametersKeepTheirs()
    {
        var address = CliTypeIdentity.ManagedByReference(Owner(isValueType: true));
        var onStruct = Instance(Owner(isValueType: true), address, LongType);

        Assert.Null(Reader.Read(onStruct, 0));
        Assert.Equal(address, Reader.Read(onStruct, 1));
        Assert.Equal(LongType, Reader.Read(onStruct, 2));
        Assert.Null(Reader.Read(onStruct, 3));
    }

    [Fact]
    public void AClassMethodsThisAndAStaticMethodsArgumentsKeepTheirTypes()
    {
        var onClass = Instance(Owner(isValueType: false), LongType);

        Assert.Equal(Owner(isValueType: false), Reader.Read(onClass, 0));
        Assert.Equal(LongType, Reader.Read(onClass, 1));
        Assert.Equal(Ints, Reader.Read(Run, 0));
    }

    [Fact]
    public void RejectsAMissingArgumentReader() =>
        Assert.Throws<ArgumentNullException>(() => new ReceiverFlowArgumentTypeReader(null!));
}
