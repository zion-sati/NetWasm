// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.Tests;

/// <summary>Every class that is given another one refuses to be made without it.</summary>
public sealed class ConstructorGuardTests
{
    public static TheoryData<string, int> Dependencies()
    {
        var data = new TheoryData<string, int>();
        foreach (var type in typeof(ProjectLoader).Assembly.GetTypes().Where(static type => type is { IsClass: true, IsAbstract: false } && !type.IsDefined(typeof(CompilerGeneratedAttribute))))
            foreach (var parameter in type.GetConstructors().SelectMany(static constructor => constructor.GetParameters()).Where(IsGuarded))
                data.Add(type.FullName!, parameter.Position);
        return data;
    }

    // Records hold what they are given; the rest is an interface, a factory or Roslyn's configuration.
    private static bool IsGuarded(ParameterInfo parameter) => parameter.Member.DeclaringType!.GetMethod("<Clone>$") is null
        && (parameter.ParameterType.IsInterface && parameter.ParameterType.Namespace!.StartsWith("NetWasm", StringComparison.Ordinal)
            || parameter.ParameterType.IsAssignableTo(typeof(Delegate)) || parameter.ParameterType == typeof(AnalyzerConfigSet) || parameter.ParameterType == typeof(CultureInfo) || parameter.ParameterType == typeof(TimeProvider));

    [Theory]
    [MemberData(nameof(Dependencies))]
    public void RefusesToBeMadeWithoutIt(string type, int position)
    {
        var constructor = typeof(ProjectLoader).Assembly.GetType(type, throwOnError: true)!.GetConstructors().Single();
        var arguments = constructor.GetParameters().Select(parameter => parameter.Position == position ? null : Stand(parameter.ParameterType)).ToArray();

        var failure = Assert.IsType<ArgumentNullException>(Assert.Throws<TargetInvocationException>(() => constructor.Invoke(arguments)).InnerException);

        Assert.Equal(constructor.GetParameters()[position].Name, failure.ParamName);
    }

    private static object? Stand(Type type) => type switch
    {
        { IsInterface: true } => typeof(DispatchProxy).GetMethod(nameof(DispatchProxy.Create), 2, [])!.MakeGenericMethod(type, typeof(Unused)).Invoke(null, null),
        _ when type.IsAssignableTo(typeof(Delegate)) => Idle(type.GetMethod("Invoke")!, type),
        _ => null,
    };

    private static Delegate Idle(MethodInfo method, Type type) =>
        Expression.Lambda(type, Expression.Default(method.ReturnType), method.GetParameters().Select(static parameter => Expression.Parameter(parameter.ParameterType))).Compile();

    public class Unused : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => throw new NotSupportedException();
    }
}
