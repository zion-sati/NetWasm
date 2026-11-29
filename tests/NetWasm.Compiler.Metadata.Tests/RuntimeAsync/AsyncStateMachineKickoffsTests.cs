// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync;

// A method is a kickoff where its [AsyncStateMachine] names a machine nested in its own type: the attribute's argument
// is the machine's serialized name, its last nested segment the machine's name, an assembly-qualified name read up to
// its comma. An attribute the assembly defines itself, as CoreLib does, counts; an argument that is not one string, an
// escaped name, a name with no nesting, a machine the type does not nest or one without MoveNext names no machine.
public sealed class AsyncStateMachineKickoffsTests
{
    [Fact]
    public void OnlyAnArgumentNamingANestedMachineMakesAKickoff()
    {
        var assembly = new PersistedAssemblyBuilder(new AssemblyName("Kickoffs"), typeof(object).Assembly);
        var module = assembly.DefineDynamicModule("Kickoffs.dll");
        var attribute = module.DefineType("System.Runtime.CompilerServices.AsyncStateMachineAttribute",
            TypeAttributes.Public | TypeAttributes.Sealed, typeof(Attribute));
        var constructor = attribute.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, [typeof(Type)]);
        constructor.GetILGenerator().Emit(OpCodes.Ret);
        // A generic attribute of another name: its constructor's owner is a type specification.
        var generic = module.DefineType("System.Runtime.CompilerServices.Generic`1", TypeAttributes.Public, typeof(Attribute));
        generic.DefineGenericParameters("T");
        var genericConstructor = generic.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, [typeof(Type)]);
        genericConstructor.GetILGenerator().Emit(OpCodes.Ret);
        var owner = module.DefineType("N.C", TypeAttributes.Public);
        var machine = owner.DefineNestedType("<M>d__0", TypeAttributes.NestedPrivate | TypeAttributes.Sealed);
        machine.DefineMethod("Other", MethodAttributes.Public, typeof(void), []).GetILGenerator().Emit(OpCodes.Ret);
        machine.DefineMethod("MoveNext", MethodAttributes.Public, typeof(void), []).GetILGenerator().Emit(OpCodes.Ret);
        var noMoveNext = owner.DefineNestedType("<N>d__1", TypeAttributes.NestedPrivate | TypeAttributes.Sealed);
        noMoveNext.DefineMethod("Other", MethodAttributes.Public, typeof(void), []).GetILGenerator().Emit(OpCodes.Ret);
        void Kickoff(string name, byte[] argument, ConstructorInfo? by = null)
        {
            var method = owner.DefineMethod(name, MethodAttributes.Public | MethodAttributes.Static, typeof(void), []);
            method.GetILGenerator().Emit(OpCodes.Ret);
            method.SetCustomAttribute(by ?? constructor, argument);
        }
        Kickoff("Found", Argument("N.C+<M>d__0"));
        Kickoff("Qualified", Argument("N.C+<M>d__0, Kickoffs, Version=1.0.0.0"));
        Kickoff("Escaped", Argument(@"N.C+<M\+>d__0"));
        Kickoff("Unnested", Argument("<M>d__0"));
        Kickoff("Missing", Argument("N.C+<X>d__9"));
        Kickoff("NoMoveNext", Argument("N.C+<N>d__1"));
        Kickoff("Short", [1, 0]);
        Kickoff("Prolog", [2, 0, 1, (byte)'x', 0, 0]);
        Kickoff("Null", [1, 0, 0xFF, 0, 0]);
        Kickoff("Generic", Argument("N.C+<M>d__0"), TypeBuilder.GetConstructor(generic.MakeGenericType(typeof(int)), genericConstructor));
        attribute.CreateType();
        generic.CreateType();
        machine.CreateType();
        noMoveNext.CreateType();
        owner.CreateType();
        using var stream = new MemoryStream();
        assembly.Save(stream);
        stream.Position = 0;
        using var pe = new PEReader(stream);
        var reader = pe.GetMetadataReader();

        var kickoffs = AsyncStateMachineKickoffs.Find(reader);

        Assert.Equal(["Found", "Qualified"], kickoffs.Keys.Select(method => reader.GetString(reader.GetMethodDefinition(method).Name)).Order());
        Assert.All(kickoffs.Values, kickoff =>
        {
            Assert.Equal("<M>d__0", reader.GetString(reader.GetTypeDefinition(kickoff.Machine).Name));
            Assert.Equal("MoveNext", reader.GetString(reader.GetMethodDefinition(kickoff.MoveNext).Name));
        });
    }

    [Fact]
    public void OnlyTheTaskBuildersAreTaken()
    {
        static CliTypeIdentity Builder(string name) =>
            CliTypeIdentity.Named(new("System.Private.CoreLib"), "System.Runtime.CompilerServices", name, true);

        Assert.True(AsyncStateMachineKickoffs.TakesBuilder(Builder("AsyncTaskMethodBuilder")));
        Assert.True(AsyncStateMachineKickoffs.TakesBuilder(
            CliTypeIdentity.GenericInstantiation(Builder("AsyncTaskMethodBuilder`1"), [CliTypeIdentity.FromStackKind(CliValueKind.I4)])));
        Assert.False(AsyncStateMachineKickoffs.TakesBuilder(Builder("PoolingAsyncValueTaskMethodBuilder")));
        Assert.False(AsyncStateMachineKickoffs.TakesBuilder(CliTypeIdentity.GenericParameter(method: false, 0)));
        Assert.False(AsyncStateMachineKickoffs.TakesBuilder(CliTypeIdentity.SzArray(Builder("AsyncTaskMethodBuilder"))));
    }

    // A custom attribute blob with one string argument and no named arguments.
    private static byte[] Argument(string value)
    {
        var text = Encoding.UTF8.GetBytes(value);
        return [1, 0, (byte)text.Length, .. text, 0, 0];
    }
}
