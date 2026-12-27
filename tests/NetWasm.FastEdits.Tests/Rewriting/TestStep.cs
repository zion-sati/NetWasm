// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Mono.Cecil;
using Mono.Cecil.Cil;
using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.Tests.Rewriting;

/// <summary>
/// Does to an assembly what Avalonia's step does: it adds types and members, so that all numbers of the metadata move, and it
/// gives another body to methods named "Load" and to those that call the loader of XAML.
/// </summary>
internal static class TestStep
{
    public static EmittedAssembly Run(EmittedAssembly source)
    {
        using var module = ModuleDefinition.ReadModule(new MemoryStream([.. source.Assembly]), new ReaderParameters
        {
            ReadSymbols = true,
            SymbolReaderProvider = new PortablePdbReaderProvider(),
            SymbolStream = new MemoryStream([.. source.Symbols]),
        });
        var types = module.Types.SelectMany(All).ToArray();
        var added = new TypeDefinition("Compiled", "AAA", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed, module.TypeSystem.Object);
        module.Types.Insert(1, added);
        var build = Method(added, "Build", module);
        foreach (var type in types.Where(static type => type.Name.StartsWith('C')))
        {
            type.Fields.Insert(0, new FieldDefinition("!added", FieldAttributes.Private | FieldAttributes.Static, module.TypeSystem.String));
            Method(type, "!Populate", module);
            foreach (var method in type.Methods.Where(static method => method.HasBody && (method.Name == "Load" || method.Body.Instructions.Any(static one => one.Operand is MethodReference { Name: "Load", DeclaringType.Name: "AvaloniaXamlLoader" }))))
            {
                var code = method.Body.GetILProcessor();
                code.InsertBefore(method.Body.Instructions[0], code.Create(OpCodes.Call, build));
            }
        }
        var main = types.Single(static type => type.Name == "CMain");
        main.Methods.Remove(main.Methods.Single(static method => method.Name == "Removed"));
        main.Methods.Single(static method => method.Name == "Cleared").DebugInformation.SequencePoints.Clear();
        types.Single(static type => type.Name == "CFirst").Methods.Single(static method => method.Name == "Shortened").DebugInformation.SequencePoints.RemoveAt(0);
        using var assembly = new MemoryStream();
        using var symbols = new MemoryStream();
        module.Write(assembly, new WriterParameters { WriteSymbols = true, SymbolStream = symbols, SymbolWriterProvider = new PortablePdbWriterProvider() });
        return new([.. assembly.ToArray()], [.. symbols.ToArray()], source.Diagnostics);
    }

    private static MethodDefinition Method(TypeDefinition type, string name, ModuleDefinition module)
    {
        var method = new MethodDefinition(name, MethodAttributes.Public | MethodAttributes.Static, module.TypeSystem.Void);
        method.Body.GetILProcessor().Emit(OpCodes.Ret);
        type.Methods.Insert(0, method);
        return method;
    }

    private static IEnumerable<TypeDefinition> All(TypeDefinition type) => type.NestedTypes.SelectMany(All).Prepend(type);
}
