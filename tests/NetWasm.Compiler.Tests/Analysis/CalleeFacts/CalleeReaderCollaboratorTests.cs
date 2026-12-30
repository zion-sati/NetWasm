// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.CalleeFacts;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.LibraryMessages;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Analysis.CalleeFacts;

public sealed class CalleeReaderCollaboratorTests
{
    [Theory]
    [InlineData(typeof(CalleeReaders))]
    [InlineData(typeof(ReturningMethodClassifier))]
    [InlineData(typeof(ConstantStringMethodReader))]
    [InlineData(typeof(LookupKindReader))]
    [InlineData(typeof(LookupResultReader))]
    [InlineData(typeof(AcceleratedVectorAnswerReader))]
    [InlineData(typeof(NonReturningCallRewriter))]
    [InlineData(typeof(ConstantStringCallRewriter))]
    [InlineData(typeof(HardwareIntrinsicSupportCallRewriter))]
    public void AMissingCollaboratorIsNamed(Type type)
    {
        var constructor = Assert.Single(type.GetConstructors());
        var parameters = constructor.GetParameters();
        object?[] all = [.. parameters.Select(static parameter => Unused(parameter.ParameterType))];
        Assert.NotNull(constructor.Invoke(all));

        for (var index = 0; index < parameters.Length; index++)
        {
            var one = (object?[])all.Clone();
            one[index] = null;
            var failure = Assert.IsType<ArgumentNullException>(Assert.Throws<TargetInvocationException>(() => constructor.Invoke(one)).InnerException);
            Assert.Equal(parameters[index].Name, failure.ParamName);
        }
    }

    [Fact]
    public void TheFactoryNeedsTheReaders() => Assert.Throws<ArgumentNullException>("readers", () => CallerViewFingerprinterFactory.Create(null!, null!, null!, default));

    private static object? Unused(Type type) => typeof(EmissionFixtures).GetMethod(nameof(EmissionFixtures.Fake))!.MakeGenericMethod(type)
        .Invoke(null, [(Func<MethodInfo, object?[], object?>)(static (_, _) => null)]);
}
