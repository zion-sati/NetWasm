// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.InterfaceMembers;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.InterfaceMembers.InterfaceMemberFixtures;

namespace NetWasm.Compiler.Tests.Analysis.InterfaceMembers;

public sealed class MethodArgumentBinderTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ResolvesTheMethodOnItsDeclaringTypesArgumentsWithTheOnesGiven(bool generic)
    {
        var owner = generic ? CliTypeIdentity.GenericInstantiation(Named("Owner"), [Int]) : Named("Owner");
        var method = Method(20, owner);
        var instances = new Instances(method);

        var bound = new MethodArgumentBinder(instances, new Names()).Bind(method, [Long]);

        Assert.Same(method, bound);
        Assert.Equal((Assembly, 20, "name of Run", 0), instances.Asked);
        Assert.Equal(generic ? new[] { Int } : [], instances.Context!.Value.TypeArguments);
        Assert.Equal([Long], instances.Context.Value.MethodArguments);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new MethodArgumentBinder(null!, new Names()));
        Assert.Throws<ArgumentNullException>(() => new MethodArgumentBinder(new Instances(Method(20, Named("Owner"))), null!));
    }

    private sealed class Names : ISymbolFormatter
    {
        public string Format(EntityKey key) => throw new InvalidOperationException("Only the method is named.");

        public string Format(MethodDefinitionModel method) => "name of " + method.Name;
    }

    private sealed class Instances(MethodInstanceModel result) : IMethodInstanceResolver
    {
        public (AssemblyIdentity, int, string, int) Asked { get; private set; }

        public CliGenericContext? Context { get; private set; }

        public MethodInstanceModel ResolveMethodInstance(
            AssemblyIdentity source, int metadataToken, string methodDisplayName, int ilOffset, CliGenericContext? genericContext = null)
        {
            (Asked, Context) = ((source, metadataToken, methodDisplayName, ilOffset), genericContext);
            return result;
        }
    }
}
