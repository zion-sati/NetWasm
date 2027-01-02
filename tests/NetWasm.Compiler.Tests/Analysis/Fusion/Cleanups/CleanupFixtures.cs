// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Cleanups;

using static ObjectReplacementFixtures;

// Pair is the iterator, and First its state.
internal static class CleanupFixtures
{
    internal static readonly MethodInstanceModel Dispose = Method(0x11, "Dispose", isStatic: false, Pair);
    internal static readonly MethodInstanceModel Next = Method(0x12, "MoveNext", isStatic: false, Pair);
    internal static readonly MethodInstanceModel Finally = Method(0x13, "Finally", isStatic: false, Pair);
    internal static readonly MethodInstanceModel Seen = Method(0x14, "Seen", isStatic: true, Other);

    internal static CilExceptionRegion Region(CilExceptionRegionKind kind, int start, int length, int handler, int handlerLength) =>
        new(kind, start, length, handler, handlerLength, kind == CilExceptionRegionKind.Catch ? new EntityKey(Assembly, 0x02000009) : null, null);

    extension(CilBuilder code)
    {
        internal CilBuilder Call(MethodInstanceModel method, CilOperation operation = CilOperation.Call) =>
            code.Op(operation, new CilOperand.MethodInstance(method));

        internal CilBuilder This() => code.Local(CilOperation.LoadArgument, 0);

        internal CilBuilder Number(int value) => code.Op(CilOperation.LoadInt32, value);

        internal CilBuilder LoadState() => code.This().Access(CilOperation.LoadField, First);

        internal CilBuilder StoreState(int value) => code.This().Number(value).Access(CilOperation.StoreField, First);
    }
}

// The bodies of the methods given; the others have none.
internal sealed class NamedBodies(params (MethodInstanceModel Method, CilMethodBody Body)[] bodies) : ICalleeMethodBodyReader, IExactArgumentBodyReader
{
    public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body)
    {
        body = bodies.FirstOrDefault(named => named.Method.CanonicalName == method.CanonicalName).Body;
        return body is not null;
    }

    public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body) => throw new NotSupportedException();

    public CilMethodBody? Read(MethodInstanceModel method, int argument, CliTypeIdentity exactType)
    {
        Assert.Equal(0, argument);
        Assert.Equal(Pair, exactType);
        return TryReadMethodBody(method, out var body) ? body : null;
    }
}
