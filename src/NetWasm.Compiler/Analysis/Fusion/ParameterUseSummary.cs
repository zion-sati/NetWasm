// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// What a callee does with an object passed to it, when all it does is read and write the object's fields and call methods
// that do no more. Returns: the callee may return the object. Calls: the calls it passes the object to, by index in its
// body, with the method each reaches for the object's exact type; inlining the callee brings them to its caller.
internal sealed record ParameterUseSummary(bool Returns, ImmutableArray<ObjectCall> Calls);

// A call an object is passed to, by index in the body, the method it reaches, and which of its arguments the object is.
internal readonly record struct ObjectCall(int Call, MethodInstanceModel Method, int Argument)
{
    // The call checks for null a receiver that is not the object, which may be null, so it stays the callvirt it is.
    public bool ChecksReceiver { get; init; }

    // What the callee does with the object shows only where it is inlined, with what the caller knows of the object.
    public bool Opens { get; init; }

    // The call is a newobj that takes the object; Method is the constructor it runs, whose argument 0 is the new object.
    public bool Constructs { get; init; }

    public CilOperation Operation => ChecksReceiver ? CilOperation.CallVirtual : CilOperation.Call;
}
