// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.TypeNames;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers;

public sealed class MetadataUpdateNotificationBodyBuilderTests
{
    [Fact]
    public void TheBodyTellsEachHandler()
    {
        using var assets = TestAssets.Create();
        using var lease = MetadataCompilationTestFactory.Load(assets.CompileSource("App", """
            using System;
            [assembly: System.Reflection.Metadata.MetadataUpdateHandler(typeof(Handler))]
            internal static class Handler
            {
                public static void ClearCache(Type[] types) { }
                public static void UpdateApplication(Type[] types) { }
            }
            public static class EntryPoint { public static int Run() => 1; }
            """), [assets.CoreLib]);
        var metadata = lease.Snapshot;
        var materializations = new MetadataCompilationMaterializationFactory();
        var types = new MetadataTypeDefinitionResolverFactory(materializations, new MetadataTypeFinderFactory(materializations)).Create(metadata);
        var methods = new MetadataMethodRepositoryFactory(materializations).Create(metadata);
        var builder = new MetadataUpdateNotificationBodyBuilder(new MetadataUpdateHandlerFinder(new AttributeTypeNameReader(new TypeDefinitionNameReader())), metadata, types, methods);
        var notification = metadata.Types.Single(static type => type.FullName == MetadataUpdateNotificationBodyBuilder.Type);
        MethodInstanceModel Member(string name) => metadata.Methods.Where(method => method.DeclaringType == notification.Key && method.Name == name)
            .Select(method => new MethodInstanceModel(method, CliTypeIdentity.FromDefinition(notification), [], method.Signature)).Single();

        var body = builder.Build(Member("NotifyAll"))!;

        Assert.Equal([CilOperation.LoadFunction, CilOperation.Call, CilOperation.LoadFunction, CilOperation.Call, CilOperation.Return],
            body.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(["ClearCache", "Notify", "UpdateApplication", "Notify"], body.Instructions.Take(4)
            .Select(instruction => methods.GetMethod(Assert.IsType<CilOperand.Entity>(instruction.Operand).Key).Name));
        Assert.Null(builder.Build(Member("Notify")));
        var other = metadata.Methods.First(method => method.Name == "ClearCache");
        Assert.Null(builder.Build(new(other, CliTypeIdentity.FromDefinition(metadata.Types.Single(static type => type.FullName == "Handler")), [], other.Signature)));

        Assert.Throws<ArgumentNullException>("method", () => builder.Build(null!));
        Assert.Throws<ArgumentNullException>("handlers", () => new MetadataUpdateNotificationBodyBuilder(null!, metadata, types, methods));
        Assert.Throws<ArgumentNullException>("metadata", () => new MetadataUpdateNotificationBodyBuilder(new MetadataUpdateHandlerFinder(new AttributeTypeNameReader(new TypeDefinitionNameReader())), null!, types, methods));
        Assert.Throws<ArgumentNullException>("types", () => new MetadataUpdateNotificationBodyBuilder(new MetadataUpdateHandlerFinder(new AttributeTypeNameReader(new TypeDefinitionNameReader())), metadata, null!, methods));
        Assert.Throws<ArgumentNullException>("methods", () => new MetadataUpdateNotificationBodyBuilder(new MetadataUpdateHandlerFinder(new AttributeTypeNameReader(new TypeDefinitionNameReader())), metadata, types, null!));
    }
}
