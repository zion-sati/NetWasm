// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;
using static NetWasm.Compiler.Metadata.Tests.UnsafeAccessors.Targets.AccessorFixtures;

namespace NetWasm.Compiler.Metadata.Tests.UnsafeAccessors.Targets;

public sealed class UnsafeAccessorFailureBuilderTests
{
    [Theory]
    [InlineData(nameof(UnsafeAccessorFailure.MissingMethod), "System.MissingMethodException")]
    [InlineData(nameof(UnsafeAccessorFailure.AmbiguousMatch), "System.Reflection.AmbiguousMatchException")]
    [InlineData(nameof(UnsafeAccessorFailure.FileNotFound), "System.IO.FileNotFoundException")]
    public void AFailureThrowsTheClrsExceptionThroughItsParameterlessConstructor(string failure, string name)
    {
        var types = new Exceptions();

        var built = new UnsafeAccessorFailureBuilder(types, types).Build(Enum.Parse<UnsafeAccessorFailure>(failure));

        Assert.Equal(name, built.ExceptionConstructor.DeclaringType.FullName);
        Assert.Empty(built.ExceptionConstructor.Signature.ParameterTypes);
        Assert.Empty(built.Arguments);
    }

    [Fact]
    public void AnAttributeTheClrCannotReadThrowsItsComException()
    {
        var types = new Exceptions();

        var built = new UnsafeAccessorFailureBuilder(types, types).Build(UnsafeAccessorFailure.AttributeBlobFormat);

        Assert.Equal("System.Runtime.InteropServices.COMException", built.ExceptionConstructor.DeclaringType.FullName);
        Assert.Equal(2, built.Arguments.Length);
        Assert.Equal(unchecked((int)0x801311C2), Assert.IsType<CilOperand.ConstantI4>(built.Arguments[1]).Value);
    }

    [Fact]
    public void CollaboratorsAreRequired()
    {
        var types = new Exceptions();
        Assert.Throws<ArgumentNullException>("types", () => new UnsafeAccessorFailureBuilder(null!, types));
        Assert.Throws<ArgumentNullException>("methods", () => new UnsafeAccessorFailureBuilder(types, null!));
    }

    // Each exception type has a parameterless constructor and one of a string and an int32, among other members.
    private sealed class Exceptions : ITypeFinder, IMethodRepository
    {
        private readonly Dictionary<EntityKey, MethodDefinitionModel> _methods = [];

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            var key = new EntityKey(Home, 0x02000002);
            var members = new[]
            {
                ("Other", false, MethodSignatureModel.Create(CliValueKind.Void)),
                (".ctor", true, MethodSignatureModel.Create(CliValueKind.Void)),
                (".ctor", false, MethodSignatureModel.Create(CliValueKind.Void)),
                (".ctor", false, MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.ManagedReference, CliValueKind.I4)),
            };
            var keys = members.Select((member, index) =>
            {
                var method = new EntityKey(Home, 0x06000002 + index);
                _methods[method] = new(method, key, member.Item1, member.Item2, member.Item3, 1);
                return method;
            }).ToImmutableArray();
            var split = fullName.LastIndexOf('.');
            return new(key, fullName[..split], fullName[(split + 1)..], false, [], keys);
        }

        public MethodDefinitionModel GetMethod(EntityKey key) => _methods[key];
    }
}
