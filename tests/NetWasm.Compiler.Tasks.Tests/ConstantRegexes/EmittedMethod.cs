// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

// One static method of the given CIL, in an assembly image: bodies a C# compiler does not write.
internal sealed class EmittedMethod : IDisposable
{
    private readonly PEReader _image;

    public EmittedMethod(Action<ILGenerator> body)
    {
        var assembly = new PersistedAssemblyBuilder(new AssemblyName("Emitted"), typeof(object).Assembly);
        var type = assembly.DefineDynamicModule("Emitted").DefineType(
            "Program", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
        body(type.DefineMethod("Run", MethodAttributes.Public | MethodAttributes.Static, typeof(void), []).GetILGenerator());
        type.CreateType();
        var stream = new MemoryStream();
        assembly.Save(stream);
        stream.Position = 0;
        _image = new PEReader(stream);
        Metadata = _image.GetMetadataReader();
        Body = _image.GetMethodBody(Metadata.GetMethodDefinition(Metadata.MethodDefinitions.Single()).RelativeVirtualAddress);
    }

    public MetadataReader Metadata { get; }

    public MethodBodyBlock Body { get; }

    public void Dispose() => _image.Dispose();
}
