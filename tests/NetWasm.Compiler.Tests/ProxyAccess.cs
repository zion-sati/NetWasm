// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Runtime.CompilerServices;

namespace NetWasm.Compiler.Tests;

// DispatchProxy opens an assembly to its proxies when it makes one of a non-public type there, and only that type's own
// assembly. A proxy of a public interface with an internal member, or of an interface whose methods take another assembly's
// internal types, then works only after some other test opened that assembly. Each compiler assembly is opened here before
// any test runs, so a test does not depend on which ones share its process.
internal static class ProxyAccess
{
#pragma warning disable CA2255 // This assembly is a test application: nothing else loads it.
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void OpenCompilerAssemblies()
    {
        foreach (var name in typeof(ProxyAccess).Assembly.GetReferencedAssemblies())
        {
            if (!name.Name!.StartsWith("NetWasm.Compiler", StringComparison.Ordinal)) continue;
            if (Array.Find(Assembly.Load(name).GetTypes(), Opens) is { } contract) DispatchProxy.Create(contract, typeof(UncalledProxy));
        }
    }

    private static bool Opens(Type type) => type is { IsInterface: true, IsVisible: false, ContainsGenericParameters: false } &&
        type.GetInterfaces().Length == 0 && Array.TrueForAll(type.GetMethods(), static method => !method.IsGenericMethod &&
            Array.TrueForAll(method.GetParameters(), static parameter => !parameter.ParameterType.IsByRef && !parameter.ParameterType.IsByRefLike));
}

// A proxy no test calls. Its type can be neither sealed nor hidden, as DispatchProxy derives from it.
public class UncalledProxy : DispatchProxy
{
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => throw new NotSupportedException();
}
