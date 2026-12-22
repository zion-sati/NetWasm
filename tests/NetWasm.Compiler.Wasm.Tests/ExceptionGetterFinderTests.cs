// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class ExceptionGetterFinderTests
{
    private static readonly AssemblyIdentity Assembly = EmitterTestSupport.EntryKey.Assembly;

    private static MethodDefinitionModel Method(int token, EntityKey type, string name) =>
        new(new(Assembly, token), type, name, true, new(CliValueKind.Void, []), 1);

    // A method of a getter's name on another type is no getter, nor is a method of the helpers' type with another name.
    [Fact]
    public void FindsEachGetterOfTheHelpersTypeByItsKindsTag()
    {
        var helpers = new EntityKey(Assembly, 0x02000010);
        var other = new EntityKey(Assembly, 0x02000011);
        var methods = new[]
        {
            Method(0x06000010, helpers, "GetIndexOutOfRangeException"),
            Method(0x06000011, other, "GetNullReferenceException"),
            Method(0x06000012, helpers, "GetNullReferenceException"),
            Method(0x06000013, helpers, "Unrelated"),
            Method(0x06000014, helpers, "ReportDispatchMiss"),
        };
        var program = new ThrowProgram(methods)
        {
            Types =
            {
                [helpers] = new(helpers, "System", "RuntimeExceptionHelpers", false, [], []),
                [other] = new(other, "Example", "RuntimeExceptionHelpers", false, [], []),
            },
        };

        var getters = Create(program).Find(
            [.. methods.Select(static method => new ManagedDefinitionEmission(default!, method.Key))],
            new ThrowFunctionIndices
            {
                [new(Assembly, 0x06000010)] = 51,
                [new(Assembly, 0x06000012)] = 50,
                [new(Assembly, 0x06000014)] = 52,
            });

        Assert.Equal(
            new Dictionary<int, int>
            {
                [RuntimeExceptionGetters.Tag(ManagedExceptionKind.IndexOutOfRange)] = 51,
                [RuntimeExceptionGetters.Tag(ManagedExceptionKind.NullReference)] = 50,
                [RuntimeExceptionGetters.Tag(ManagedExceptionKind.DispatchMiss)] = 52,
            },
            getters.ToDictionary());
    }

    [Fact]
    public void AProgramWithoutEmittedMethodsHasNoGetters()
    {
        Assert.Empty(Create(new ThrowProgram([])).Find([], new ThrowFunctionIndices()));
    }

    [Fact]
    public void RejectsMissingDependenciesAndIndices()
    {
        var program = new ThrowProgram([]);

        Assert.Throws<ArgumentNullException>(() => new ExceptionGetterFinder(null!, program));
        Assert.Throws<ArgumentNullException>(() => new ExceptionGetterFinder(program, null!));
        Assert.Throws<ArgumentNullException>(() => Create(program).Find([], null!));
    }

    private static IExceptionGetterFinder Create(ThrowProgram program) =>
        Assert.IsAssignableFrom<IExceptionGetterFinder>(new ExceptionGetterFinder(program, program));
}
