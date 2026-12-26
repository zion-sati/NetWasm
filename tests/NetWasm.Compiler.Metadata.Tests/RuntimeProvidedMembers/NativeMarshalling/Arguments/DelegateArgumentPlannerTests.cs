// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results;
using static NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling.SignatureTypes;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling.Arguments;

public sealed class DelegateArgumentPlannerTests
{
    private readonly NamedDelegateTypes _delegates = new();
    private readonly DelegateArgumentPlanner _byValue;
    private readonly ByReferenceDelegateArgumentPlanner _byReference;

    public DelegateArgumentPlannerTests()
    {
        var callbacks = new NativeCallbackValidator(_delegates);
        _byValue = new DelegateArgumentPlanner(_delegates, callbacks, ConversionStubs.Members());
        _byReference = new ByReferenceDelegateArgumentPlanner(_delegates, callbacks, ConversionStubs.Members());
    }

    [Fact]
    public void ADelegatePassesAsAPointer()
    {
        var type = _delegates.Add("Callback");

        Assert.Contains(Lines(_byValue.Plan(Argument(type))), line => line.StartsWith("GetFunctionPointerForDelegate", StringComparison.Ordinal));
        Assert.Contains("LoadLocalAddress 0", Lines(_byReference.Plan(Argument(Ref(type)))));
        Assert.Null(_byValue.Plan(Argument(HandleType)));
        Assert.Null(_byReference.Plan(Argument(type)));
        Assert.Null(_byReference.Plan(Argument(Ref(HandleType))));
        Assert.Null(_byReference.Plan(Argument(Ref(Int32Type))));
    }

    // Native code may leave a function's pointer in an out argument, which it never calls as a callback.
    [Fact]
    public void OnlyADelegateThatGoesInNeedsACallback()
    {
        var type = _delegates.Add("Uncallable", callback: false);

        Rejects("Native code cannot call the delegate type 'Uncallable'", () => _byValue.Plan(Argument(type)));
        Rejects("Native code cannot call the delegate type 'Uncallable'", () => _byReference.Plan(Argument(Ref(type))));
        Assert.NotNull(_byReference.Plan(Argument(Ref(type), NativeParameterFlow.Out)));
    }
}
