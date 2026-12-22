// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// Opens the methods the body's optimizer inlined (CilMethodBody.InlinedMethods). Each copy stands where a call was,
// passing what the body passed there, and no call is left for the reducer to read. A later round may optimize the
// body again and leave the call, or inline a method whose IL makes it, and that call reaches the method's own body:
// specialized on the calls the reducer did see, the body would be wrong for it. An interface method's body inlined
// ImmutableQueue<int>.Enqueue, so the only call left passed Enqueue the 6 of ImmutableQueue.Create(6); Enqueue was
// specialized to push 6, and once the caller inlined the interface method, the Enqueue(7) it then made pushed 6.
internal sealed class InlinedMethodOpener : IInlinedMethodOpener
{
    public void Open(bool[] open, MethodPlaces places, ManagedMethodBody body)
    {
        foreach (var name in body.Body.InlinedMethods)
        {
            if (places.TryFind(name, out var position)) open[position] = true;
        }
    }
}
