// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.MethodLookups;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.MethodLookups;

public sealed class DeclaredMethodResolverTests
{
    private readonly LookupWorld _world = new();

    [Fact]
    public void AMethodOfAGenericTypeHasItsArguments()
    {
        var list = _world.Type("List", arity: 1);
        var add = _world.Method(list, "Add", [CliTypeIdentity.GenericParameter(method: false, 0)]);
        var made = CliTypeIdentity.GenericInstantiation(list, [LookupWorld.Text]);

        var method = Resolver().Resolve(made, add);

        Assert.Equal(made, method.DeclaringType);
        Assert.Equal([LookupWorld.Text], method.Signature.ParameterSignatureTypes);
    }

    [Fact]
    public void AMethodOfAnotherTypeIsItself()
    {
        var box = _world.Type("Box");
        var run = _world.Method(box, "Run", [LookupWorld.Int]);

        var method = Resolver().Resolve(box, run);

        Assert.Equal((run, box), (method.Definition, method.DeclaringType));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var box = _world.Type("Box");
        Assert.Throws<ArgumentNullException>(() => Resolver().Resolve(null!, _world.Method(box, "Run", [])));
        Assert.Throws<ArgumentNullException>(() => Resolver().Resolve(box, null!));
    }

    private DeclaredMethodResolver Resolver() => new(_world, _world);
}
