// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Assemblies.Attributes;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.TypeNames;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers;

public sealed class MetadataUpdateHandlerFinderTests
{
    private readonly MetadataUpdateHandlerFinder _finder = new(new AttributeTypeNameReader(new TypeDefinitionNameReader()));

    // The library's come before those of the program that uses it, and every ClearCache before any UpdateApplication. Methods
    // of the same names that take something else, or belong to an object, are no handler's.
    [Fact]
    public void EveryHandlersMethodsAreFoundInTheOrderOfTheCalls()
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileSource("Library", """
            using System;
            [assembly: System.Reflection.Metadata.MetadataUpdateHandler(typeof(Views.Cache))]
            namespace Views
            {
                public static class Cache
                {
                    private static void UpdateApplication(Type[] types) { }
                    internal static void ClearCache(Type[] types) { }
                }
            }
            """);
        var application = assets.CompileSource("App", """
            using System;
            [assembly: System.Reflection.Metadata.MetadataUpdateHandler(typeof(EntryPoint.Handler))]
            [assembly: System.Reflection.Metadata.MetadataUpdateHandler(typeof(Clearing))]
            public sealed class Clearing
            {
                public static void ClearCache(Type[] types) { }
                public static void ClearCache() { }
                public static void ClearCache(object[] types) { }
                public static void ClearCache(Type types) { }
                public static int UpdateApplication(Type[] types) => 0;
                public void UpdateApplication(Type[] types, int count) { }
            }
            public sealed class Instances { public void ClearCache(Type[] types) { } public static void UpdateApplication(Type[] types) { } }
            public static class EntryPoint
            {
                internal static class Handler { public static void UpdateApplication(Type[] types) { } }
                public static Type Run() => typeof(Views.Cache);
            }
            """, library);
        using var lease = MetadataCompilationTestFactory.Load(application, [library, assets.CoreLib]);
        var types = lease.Snapshot.Types.ToDictionary(static type => type.Key, static type => type.FullName);

        Assert.Equal(["Views.Cache.ClearCache", "Clearing.ClearCache", "Views.Cache.UpdateApplication", "EntryPoint+Handler.UpdateApplication"],
            _finder.Find(lease.Snapshot).Select(method => $"{types[method.DeclaringType]}.{method.Name}"));
    }

    [Fact]
    public void AProgramWithoutHandlersHasNone()
    {
        using var assets = TestAssets.Create();
        using var lease = MetadataCompilationTestFactory.Load(
            assets.CompileSource("App", "public static class EntryPoint { public static int Run() => 1; }"), [assets.CoreLib]);

        Assert.Empty(_finder.Find(lease.Snapshot));
    }

    [Fact]
    public void NeedsItsCollaboratorAndTheProgram()
    {
        Assert.Throws<ArgumentNullException>("names", () => new MetadataUpdateHandlerFinder(null!));
        Assert.Throws<ArgumentNullException>("metadata", () => _finder.Find(null!));
    }
}
