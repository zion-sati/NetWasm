// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests.Planning;

public sealed class FilterNamerTests
{
    private static readonly EntityKey Key = new(new("App"), 0x06000001);

    // A method keeps its filters' names until an edit writes another body or another local for it.
    [Fact]
    public void AFilterIsNamedByItsMethodPlaceAndBody()
    {
        var name = Name(Method("M", 1), 4);

        Assert.StartsWith("M@4:", name, StringComparison.Ordinal);
        Assert.Equal(name, Name(Method("M", 1), 4));
        Assert.Equal(6, new[] { name, Name(Method("N", 1), 4), Name(Method("M", 1), 5), Name(Method("M", 2), 4),
            Name(Method("M", 1, CliTypeIdentity.Primitive("i4", CliValueKind.I4)), 4), Name(Method("M", 1, CliTypeIdentity.Primitive("i8", CliValueKind.I8)), 4) }.Distinct().Count());
    }

    [Fact]
    public void NeedsItsMethod() => Assert.Throws<ArgumentNullException>("method", () => new FilterNamer().Name(null!, 0));

    private static string Name(StructuredMethodEmission method, int offset) => new FilterNamer().Name(method, offset);

    private static StructuredMethodEmission Method(string name, int value, params ImmutableArray<CliTypeIdentity> locals)
    {
        var header = new StructuredMethodHeader(new(Key, new(Key.Assembly, 0x02000001), name, true, MethodSignatureModel.Create(CliValueKind.Void), 0), null, 1, [], locals,
            [new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(value))]);
        return new(new(name), ExceptionGroupShapes.Method([], []) with { Header = header });
    }
}
