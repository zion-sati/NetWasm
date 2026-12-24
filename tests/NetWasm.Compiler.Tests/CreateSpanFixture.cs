// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

public enum CreateSpanFault
{
    None,
    NullTarget,
    DeclaringAssembly,
    // A program's own RuntimeHelpers, such as a polyfill, whose CreateSpan returns whatever it wrote.
    ProgramsOwnHelpers,
    DeclaringName,
    MethodName,
    Instance,
    NonPublic,
    Arity,
    MethodArguments,
    MultipleMethodArguments,
    OpenElement,
    ParameterCount,
    MultipleParameters,
    HandleAssembly,
    HandleName,
    ReturnShape,
    ReturnName,
    ReturnAssembly,
    ReturnElement,
    ReturnArguments,
    MultipleReturnArguments,
    UnsupportedElement,
    InstanceField,
    DefaultData,
    EmptyData,
    PartialElement,
}

internal sealed class CreateSpanDefinitions : ITypeDefinitionResolver
{
    public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => identity.FullName switch
    {
        "App.Referenced" => new(new(new AssemblyIdentity("App"), 0x02000002), "App", "Referenced", true, [], [])
        { IsEnum = true, EnumUnderlyingType = CliTypeIdentity.Primitive("i2", CliValueKind.I4) },
        "App.Pair" => new(new(new AssemblyIdentity("App"), 0x02000003), "App", "Pair", true, [], []),
        _ => throw new KeyNotFoundException(identity.CanonicalName),
    };
}

internal sealed class CreateSpanFixture
{
    public static ITypeDefinitionResolver Definitions { get; } = new CreateSpanDefinitions();

    public CreateSpanFixture(
        CreateSpanFault fault = CreateSpanFault.None,
        string elementCanonicalName = "u1",
        CliValueKind elementStackKind = CliValueKind.I4,
        int elementSize = 1,
        CliTypeIdentity? element = null)
    {
        var core = new AssemblyIdentity("NetWasm.CoreLib");
        var other = new AssemblyIdentity("Other");
        Element = element ?? (fault == CreateSpanFault.OpenElement
            ? CliTypeIdentity.GenericParameter(method: true, 0)
            : fault == CreateSpanFault.UnsupportedElement
                ? CliTypeIdentity.Primitive(
                    "nativeint",
                    CliValueKind.NativeInt)
                : fault == CreateSpanFault.PartialElement
                    ? CliTypeIdentity.Primitive("u4", CliValueKind.I4)
                : CliTypeIdentity.Primitive(
                    elementCanonicalName,
                    elementStackKind));
        var spanDefinition = CliTypeIdentity.Named(
            fault == CreateSpanFault.ReturnAssembly ? other : core,
            "System",
            fault == CreateSpanFault.ReturnName ? "OtherSpan`1" : "ReadOnlySpan`1",
            isValueType: true);
        Span = fault == CreateSpanFault.ReturnShape
            ? CliTypeIdentity.Primitive("i4", CliValueKind.I4)
            : CliTypeIdentity.GenericInstantiation(
                spanDefinition,
                fault switch
                {
                    CreateSpanFault.ReturnArguments => [],
                    CreateSpanFault.MultipleReturnArguments => [Element, Element],
                    _ => [fault == CreateSpanFault.ReturnElement
                        ? CliTypeIdentity.Primitive("i4", CliValueKind.I4)
                        : Element],
                });
        var handle = CliTypeIdentity.Named(
            fault == CreateSpanFault.HandleAssembly ? other : core,
            "System",
            fault == CreateSpanFault.HandleName
                ? "OtherHandle"
                : "RuntimeFieldHandle",
            isValueType: true);
        var helpersAssembly = fault == CreateSpanFault.ProgramsOwnHelpers ? other : core;
        var runtimeHelpers = CliTypeIdentity.Named(
            fault is CreateSpanFault.DeclaringAssembly or CreateSpanFault.ProgramsOwnHelpers ? other : core,
            "System.Runtime.CompilerServices",
            fault == CreateSpanFault.DeclaringName
                ? "OtherHelpers"
                : "RuntimeHelpers",
            isValueType: false);
        var definition = new MethodDefinitionModel(
            new(helpersAssembly, 1),
            new(helpersAssembly, 2),
            fault == CreateSpanFault.MethodName ? "Other" : "CreateSpan",
            fault != CreateSpanFault.Instance,
            MethodSignatureModel.Create(
                Span,
                fault switch
                {
                    CreateSpanFault.ParameterCount => [],
                    CreateSpanFault.MultipleParameters => [handle, handle],
                    _ => [handle],
                }),
            0)
        {
            GenericArity = fault == CreateSpanFault.Arity ? 0 : 1,
            IsPublic = fault != CreateSpanFault.NonPublic,
        };
        Target = new(
            definition,
            runtimeHelpers,
            fault switch
            {
                CreateSpanFault.MethodArguments => [],
                CreateSpanFault.MultipleMethodArguments => [Element, Element],
                _ => [Element],
            },
            definition.Signature);
        var owner = CliTypeIdentity.Named(
            core,
            "",
            "<PrivateImplementationDetails>",
            isValueType: false);
        var dataType = CliTypeIdentity.Named(
            core,
            "",
            "__StaticArrayInitTypeSize2",
            isValueType: true);
        byte[] bytes = fault switch
        {
            CreateSpanFault.EmptyData => [],
            CreateSpanFault.PartialElement => [1, 2],
            _ => new byte[checked(elementSize * 2)],
        };
        var field = new FieldDefinitionModel(
            new(core, 3),
            new(core, 4),
            "Data",
            dataType,
            fault != CreateSpanFault.InstanceField);
        if (fault != CreateSpanFault.DefaultData)
        {
            field = field with { InitialData = [.. bytes] };
        }
        Field = new(field, owner, dataType);
    }

    public CliTypeIdentity Element { get; }
    public CliTypeIdentity Span { get; }
    public MethodInstanceModel Target { get; }
    public FieldInstanceModel Field { get; }
}
