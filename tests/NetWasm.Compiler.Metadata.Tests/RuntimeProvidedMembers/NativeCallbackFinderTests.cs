// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers;

public sealed class NativeCallbackFinderTests
{
    private static readonly AssemblyIdentity Program = new("Program");
    private static readonly CliTypeIdentity Callee = CliTypeIdentity.Named(Program, "", "Callee", false);
    private static readonly CliTypeIdentity Other = CliTypeIdentity.Named(Program, "", "Other", false);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity String = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Class = CliTypeIdentity.Named(Program, "", "Class", false);

    public static TheoryData<string, bool> Signatures => new()
    {
        { "value", true }, { "value by reference", true }, { "string", true }, { "string by reference", true }, { "delegate", true },
        { "delegate by reference", true }, { "class", false }, { "handle", false },
        { "array by reference", false }, { "pointers", false }, { "functions", false }, { "classes", false },
    };

    [Theory]
    [MemberData(nameof(Signatures))]
    public void ATypeHasOneWhenItsSignatureConverts(string position, bool converts)
    {
        var type = position.Split(' ')[0] switch
        {
            "value" => Int32,
            "string" => String,
            "delegate" => Other,
            "array" => CliTypeIdentity.SzArray(Int32),
            "pointers" => CliTypeIdentity.SzArray(CliTypeIdentity.UnmanagedPointer(Int32)),
            "functions" => CliTypeIdentity.SzArray(CliTypeIdentity.FunctionPointer(new(0, 0, 0, new(CliValueKind.Void, [])))),
            "classes" => CliTypeIdentity.SzArray(Class),
            "handle" => CliTypeIdentity.Named(new(CoreLibrary.Name), "System.Runtime.InteropServices", "HandleRef", true),
            _ => Class,
        };
        if (position.EndsWith("by reference", StringComparison.Ordinal)) type = CliTypeIdentity.ManagedByReference(type);

        Assert.Equal(converts, Finder(new([type], Int32)).Find(Callee) is not null);
        Assert.Equal(converts, Finder(new([], type)).Find(Callee) is not null);
    }

    // As a parameter only: an array native code gets back would have no owner.
    [Fact]
    public void AnArrayOfValuesOrStringsIsAParameterNotAResult()
    {
        foreach (var element in new[] { Int32, String })
        {
            Assert.NotNull(Finder(new([CliTypeIdentity.SzArray(element)], Int32)).Find(Callee));
            Assert.Null(Finder(new([], CliTypeIdentity.SzArray(element))).Find(Callee));
        }
    }

    [Fact]
    public void ATypeWithoutACallbackAndNoDelegateHaveNone()
    {
        Assert.Null(Finder(new([], Int32), hasCallback: false).Find(Callee));
        Assert.Null(Finder(new([], Int32)).Find(Class));
    }

    [Fact]
    public void ItsInputsAreRequired()
    {
        var program = new Definitions(new([], Int32), true);

        Assert.Throws<ArgumentNullException>("delegates", () => new NativeCallbackFinder(null!, program));
        Assert.Throws<ArgumentNullException>("methods", () => new NativeCallbackFinder(program, null!));
        Assert.Throws<ArgumentNullException>("type", () => new NativeCallbackFinder(program, program).Find(null!));
    }

    private static NativeCallbackFinder Finder(Shape shape, bool hasCallback = true)
    {
        var program = new Definitions(shape, hasCallback);
        return new(program, program);
    }

    internal sealed record Shape(CliTypeIdentity[] Parameters, CliTypeIdentity Result);

    private sealed class Definitions(Shape shape, bool hasCallback) : INativeDelegateTypeFinder, IMethodRepository
    {
        private static readonly EntityKey Callback = new(Program, 0x06000003);

        public MethodDefinitionModel? Find(CliTypeIdentity type) => type.Equals(Callee) || type.Equals(Other)
            ? new(new(Program, 0x06000002), new(Program, 0x02000002), "Invoke", false, new MethodSignatureModel(shape.Result, [.. shape.Parameters]), 0)
            {
                NativeDelegateCallback = hasCallback ? Callback : null,
            }
            : null;

        public MethodDefinitionModel GetMethod(EntityKey key)
        {
            Assert.Equal(Callback, key);
            return new(key, new(Program, 0x02000002), "<native>InvokeCallback", true, new MethodSignatureModel(CliValueKind.Void, []), 0);
        }
    }
}
