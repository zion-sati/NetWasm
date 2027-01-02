// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability.ImportReading;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using Xunit;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.ImportReading;

public sealed class IntrinsicHelperResolverTests
{
    private static readonly MethodDefinitionModel[] Declared =
    [
        ImportFixtures.Method(1, "Equals", MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedReference), false),
        ImportFixtures.Method(2, "Equals", MethodSignatureModel.Create(
            CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.ManagedReference)),
        ImportFixtures.Method(3, "GetValueHashCode", MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedReference)),
        ImportFixtures.Method(4, "Format", MethodSignatureModel.Create(
            CliValueKind.ManagedReference, CliValueKind.I4, CliValueKind.I4, CliValueKind.I4)),
        ImportFixtures.Method(5, "Format", MethodSignatureModel.Create(
            CliValueKind.ManagedReference, CliValueKind.NativeInt, CliValueKind.I4, CliValueKind.I4)),
        ImportFixtures.Method(6, "EqualsByFirst", MethodSignatureModel.Create(
            CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.ManagedReference)),
    ];

    [Theory]
    [InlineData(nameof(RuntimeIntrinsic.ValueTypeEquals), 6, "System.Object")]
    [InlineData(nameof(RuntimeIntrinsic.ValueTypeGetHashCode), 3, "System.Object")]
    [InlineData(nameof(RuntimeIntrinsic.EnumToString), 5, "System.EnumAlgorithms")]
    [InlineData(nameof(RuntimeIntrinsic.EnumFormat), 5, "System.EnumAlgorithms")]
    public void ResolvesTheCoreLibMethodALoweringCalls(string intrinsic, int token, string owner)
    {
        var helper = Resolver(out var types).Resolve(Enum.Parse<RuntimeIntrinsic>(intrinsic))!;

        Assert.Equal(ImportFixtures.Key(token), helper.Definition.Key);
        Assert.Equal([owner], types.Asked);
        var split = owner.LastIndexOf('.');
        Assert.Equal(ImportFixtures.Named(owner[..split], owner[(split + 1)..]), helper.DeclaringType);
    }

    [Fact]
    public void MostIntrinsicsCallNone()
    {
        Assert.Null(Resolver(out var types).Resolve(RuntimeIntrinsic.StringAllocate));
        Assert.Empty(types.Asked);
    }

    [Fact]
    public void CollaboratorsAreRequired()
    {
        Assert.Equal("typeFinder",
            Assert.Throws<ArgumentNullException>(() => new IntrinsicHelperResolver(null!, new Methods())).ParamName);
        Assert.Equal("methods",
            Assert.Throws<ArgumentNullException>(() => new IntrinsicHelperResolver(new NamedTypes(), null!)).ParamName);
    }

    private static IntrinsicHelperResolver Resolver(out CoreTypes types)
    {
        types = new CoreTypes();
        return new IntrinsicHelperResolver(types, new Methods(Declared));
    }

    private sealed class CoreTypes : ITypeFinder
    {
        public System.Collections.Generic.List<string> Asked { get; } = [];

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Asked.Add(fullName);
            var split = fullName.LastIndexOf('.');
            return ImportFixtures.Type(9, fullName[..split], fullName[(split + 1)..],
                [.. System.Array.ConvertAll(Declared, method => method.Key)]);
        }
    }
}
