// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class InvokeCallFinderTests
{
    // Another virtual call, a call that names no method and a direct call are none.
    [Fact]
    public void OnlyVirtualCallsOfInvokeAreFound()
    {
        var body = Body(Method("Owner", 1, 1, returns: false),
            Calls(CilOperation.CallVirtual, Method("ToString", 60, 0, isStatic: false), 1), Row(CilOperation.CallVirtual, 1),
            Calls(CilOperation.CallVirtual, Invoke, 3), Calls(CilOperation.Call, Invoke, 3), Calls(CilOperation.CallVirtual, Invoke, 3),
            Row(CilOperation.Return, 0));

        Assert.Equal([new InvokeCall(2, Invoke), new InvokeCall(4, Invoke)], Finder().Find(body));
    }

    [Fact]
    public void EveryDependencyAndTheBodyAreRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new InvokeCallFinder(null!, new DelegateMethods()));
        Assert.Throws<ArgumentNullException>(() => new InvokeCallFinder(Resolver.Instance, null!));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!));
    }

    private static InvokeCallFinder Finder() => new(Resolver.Instance, new DelegateMethods());
}
