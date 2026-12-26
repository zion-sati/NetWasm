// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Core.Tests.NativeInterop;

public sealed class NativeCallbackDeclarationValidatorTests
{
    // Each convention desktop .NET 11 accepts on an [UnmanagedCallersOnly] method.
    [Theory]
    [InlineData]
    [InlineData("CallConvCdecl")]
    [InlineData("CallConvStdcall")]
    [InlineData("CallConvThiscall", "CallConvMemberFunction")]
    [InlineData("CallConvCdecl", "CallConvSuppressGCTransition")]
    [InlineData("CallConvSuppressGCTransition")]
    public void AcceptsEachConventionDesktopAccepts(params string[] conventions)
    {
        var method = Callback([.. conventions.Select(static name => "System.Runtime.CompilerServices." + name)]);

        new NativeCallbackDeclarationValidator().ValidateAddressTarget(method);
    }

    [Theory]
    [InlineData("calling convention 'System.Runtime.CompilerServices.CallConvFastcall' is not supported", "CallConvFastcall")]
    [InlineData("are both named", "CallConvCdecl", "CallConvStdcall")]
    public void NamesTheConventionItCannotHonor(string reason, params string[] conventions)
    {
        var method = Callback([.. conventions.Select(static name => "System.Runtime.CompilerServices." + name)]);

        var exception = Assert.Throws<CompilerException>(() =>
            new NativeCallbackDeclarationValidator().ValidateAddressTarget(method));

        Assert.Contains(reason, exception.Diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AcceptsNamedEntryPoint()
    {
        var method = Callback([]);
        method = method with
        {
            Definition = method.Definition with
            {
                NativeCallback = method.Definition.NativeCallback! with
                {
                    EntryPoint = "native_entry",
                },
            },
        };

        new NativeCallbackDeclarationValidator().ValidateAddressTarget(method);
    }

    // A delegate type's callback has no body in metadata: the compiler provides it.
    [Fact]
    public void AcceptsADelegateTypesCallback()
    {
        var method = Callback([]);
        method = method with
        {
            Definition = method.Definition with
            {
                RelativeVirtualAddress = 0,
                NativeDelegateCallbackOf = new(method.Definition.Key.Assembly, 0x06000009),
            },
        };

        Assert.True(method.Definition.HasManagedBody);
        new NativeCallbackDeclarationValidator().ValidateAddressTarget(method);
    }

    [Fact]
    public void RejectsUnsupportedDeclarationAndMethodShapes()
    {
        var baseline = Callback([]);
        var integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var genericType = CliTypeIdentity.Named(
            new AssemblyIdentity("Callbacks"),
            "Fixture",
            "Callbacks`1",
            isValueType: false);
        foreach (var method in new[]
        {
            baseline with { Definition = baseline.Definition with { NativeCallback = null } },
            baseline with { Definition = baseline.Definition with { IsStatic = false } },
            baseline with { Definition = baseline.Definition with { IsAbstract = true } },
            baseline with { Definition = baseline.Definition with { RelativeVirtualAddress = 0 } },
            baseline with { Definition = baseline.Definition with { GenericArity = 1 } },
            baseline with
            {
                DeclaringType = CliTypeIdentity.GenericParameter(method: false, 0),
            },
            baseline with
            {
                DeclaringType = CliTypeIdentity.GenericInstantiation(genericType, [integer]),
            },
            baseline with { MethodArguments = [integer] },
            baseline with { Definition = baseline.Definition with
            {
                NativeImport = new(
                    "fixture",
                    "entry",
                    System.Reflection.MethodImportAttributes.CallingConventionCDecl,
                    false,
                    false,
                    null),
            } },
            baseline with { Definition = baseline.Definition with
            {
                JSImport = new("callback", "module"),
            } },
            baseline with { Definition = baseline.Definition with
            {
                UnboundJSImport = new("callback", "module"),
            } },
            baseline with { Definition = baseline.Definition with
            {
                JSExport = new("callback"),
            } },
            baseline with { Definition = baseline.Definition with
            {
                WitImport = new("fixture:callbacks/api", "callback"),
            } },
            baseline with { Definition = baseline.Definition with
            {
                WitExport = new("fixture:callbacks/api", "callback"),
            } },
            baseline with { Definition = baseline.Definition with
            {
                WitPostReturn = new("fixture:callbacks/api", "callback"),
            } },
            baseline with { Definition = baseline.Definition with { NativeCallback =
                baseline.Definition.NativeCallback! with { EntryPoint = " " } } },
            baseline with { Definition = baseline.Definition with { NativeCallback =
                baseline.Definition.NativeCallback! with { EntryPoint = "bad\nname" } } },
            baseline with { Definition = baseline.Definition with { NativeCallback =
                baseline.Definition.NativeCallback! with { IsVarArg = true } } },
            baseline with { Definition = baseline.Definition with { NativeCallback =
                baseline.Definition.NativeCallback! with {
                    CallingConventions = ["System.Runtime.CompilerServices.CallConvSwift"] } } },
            baseline with { Definition = baseline.Definition with { NativeCallback =
                baseline.Definition.NativeCallback! with { HasUnsupportedNamedArguments = true } } },
        })
        {
            var exception = Assert.Throws<CompilerException>(() =>
                new NativeCallbackDeclarationValidator().ValidateAddressTarget(method));
            Assert.Equal(DiagnosticCode.NativeInterop, exception.Diagnostic.Code);
            Assert.Equal(method.CanonicalName, exception.Diagnostic.Method);
        }
    }

    [Fact]
    public void RejectsNullMethod()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new NativeCallbackDeclarationValidator().ValidateAddressTarget(null!));
    }

    private static MethodInstanceModel Callback(string[] conventions)
    {
        var assembly = new AssemblyIdentity("Callbacks");
        var declaring = CliTypeIdentity.Named(
            assembly,
            "Fixture",
            "Callbacks",
            isValueType: false);
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4);
        var definition = new MethodDefinitionModel(
            new(assembly, 1),
            new(assembly, 2),
            "Callback",
            true,
            signature,
            1)
        {
            NativeCallback = new([.. conventions], null, false, false),
        };
        return new(definition, declaring, [], signature);
    }
}
