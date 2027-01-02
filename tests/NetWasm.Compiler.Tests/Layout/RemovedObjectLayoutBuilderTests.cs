// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Tests.Layout;

// Every type an allocation could have made is laid out, in a fixed order; one that is never an object's is not.
public sealed class RemovedObjectLayoutBuilderTests : IManagedObjectLayoutBuilder
{
    private static readonly CliTypeIdentity Number = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    private readonly List<CliTypeIdentity> _built = [];

    [Fact]
    public void LaysOutEachRemovedObjectInNameOrder()
    {
        var plain = CliTypeIdentity.Named(new AssemblyIdentity("Fixture"), "Library", "Value", isValueType: false);
        var array = CliTypeIdentity.SzArray(plain);
        var rectangular = CliTypeIdentity.Array(plain, 2);
        var generic = CliTypeIdentity.GenericInstantiation(plain, [Number]);
        CliTypeIdentity[] objects = [rectangular, generic, plain, array];

        new RemovedObjectLayoutBuilder(ValidationTestData.Program() with
        {
            RemovedObjectTypes = [.. objects, Number, CliTypeIdentity.UnmanagedPointer(Number)],
        }, this).Build();

        Assert.Equal(objects.OrderBy(static type => type.CanonicalName, StringComparer.Ordinal), _built);
    }

    ObjectLayout IManagedObjectLayoutBuilder.Build(EntityKey type) => throw new InvalidOperationException();

    ObjectLayout IManagedObjectLayoutBuilder.Build(CliTypeIdentity type)
    {
        _built.Add(type);
        return new(1, 8, []);
    }
}
