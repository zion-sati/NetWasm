// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Core.Tests.NativeInterop;

// NetWasm's own modules and WASI's are the runtime's to supply; any other module name is the program's.
public sealed class ReservedImportModuleValidatorTests
{
    private readonly Recording _declarations = new();

    [Theory]
    [InlineData("netwasm.runtime", true)]
    [InlineData("netwasm:platform/platform", true)]
    [InlineData("wasi:cli/environment", true)]
    [InlineData("wasi_snapshot_preview1", true)]
    [InlineData("app:host/clock", false)]
    public void AWasmImportLinkageCannotNameTheRuntimesModules(string module, bool reserved)
    {
        var method = Method(module, linkage: true);

        Assert.Equal(reserved, ReservedImportModuleValidator.IsReserved(module));
        if (reserved)
        {
            var error = Assert.Throws<CompilerException>(() => Validator().Validate(method));
            Assert.Equal((DiagnosticCode.NativeInterop, method.CanonicalName), (error.Diagnostic.Code, error.Diagnostic.Method));
        }
        else
        {
            Validator().Validate(method);
        }
        Assert.Equal(reserved ? [] : [method], _declarations.Validated);
    }

    // Without the linkage the name is a native library's, and a method without an import is the inner validator's to refuse.
    [Fact]
    public void OnlyAWasmImportLinkageNamesAModule()
    {
        var library = Method("wasi_snapshot_preview1", linkage: false);
        var none = library with { Definition = library.Definition with { NativeImport = null } };

        Validator().Validate(library);
        Validator().Validate(none);

        Assert.Equal([library, none], _declarations.Validated);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new ReservedImportModuleValidator(null!));
        Assert.Throws<ArgumentNullException>(() => Validator().Validate(null!));
    }

    private INativeDeclarationValidator Validator() =>
        Assert.IsAssignableFrom<INativeDeclarationValidator>(new ReservedImportModuleValidator(_declarations));

    private static MethodInstanceModel Method(string module, bool linkage)
    {
        var assembly = new AssemblyIdentity("in-memory");
        var signature = MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void));
        return new(new(new(assembly, 0x06000001), new(assembly, 0x02000001), "Call", true, signature, 0)
        {
            NativeImport = new(module, "entry", MethodImportAttributes.CallingConventionCDecl, false, false, null) { HasWasmImportLinkage = linkage },
        }, CliTypeIdentity.Named(assembly, "Fixture", "Library", isValueType: false), [], signature);
    }

    private sealed class Recording : INativeDeclarationValidator
    {
        public List<MethodInstanceModel> Validated { get; } = [];

        public void Validate(MethodInstanceModel method) => Validated.Add(method);
    }
}
