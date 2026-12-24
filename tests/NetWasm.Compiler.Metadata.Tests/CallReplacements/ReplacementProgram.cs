// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.CallReplacements;

namespace NetWasm.Compiler.Metadata.Tests.CallReplacements;

// Three assemblies: Lib, App that calls Lib's members, and Better, whose static methods App's calls may call instead.
internal sealed class ReplacementProgram : IMetadataCompilationLease
{
    private const string Lib = """
        public class Old { public Old(string text, int number) { } public Old(int number) { } public void Instance(int number) { } public static Old Make(int number) => null; public static string Join(string left, string right) => left; }
        public struct Pair { public Pair(int number) { } }
        public class Of<T> { public Of(int number) { } public static int Count(int number) => 0; }
        public static class Generic { public static int Of<T>(int number) => 0; }
        public abstract class Bodiless { public abstract void Run(); }
        """;
    private const string App = """
        public class App
        {
            public static Old Construct() => new Old("text", 1);
            public static Old Call() => Old.Make(1);
            public static void Receiver(Old old) => old.Instance(1);
            public static object Constructed() => new Of<string>(1);
            public static int ConstructedStatic() => Of<string>.Count(1);
            public static int GenericMethod() => Generic.Of<string>(1);
            public static string Strings() => Old.Join("a", "b");
            public static T InGeneric<T>(T value) { new Old("text", 1); return value; }
            public static int Finally(int number) { try { if (number == 0) return 1; number++; } finally { Old.Make(number); } return 2; }
            public static void Twice() { new Old(1); new Old(2); }
            public static Pair Value() => new Pair(1);
        }
        """;
    private const string Better = """
        public static class Better
        {
            public static Old New(string text, int number) => null;
            public static Old Number(int number) => null;
            public static object Wider(int number) => null;
            public static Old Other(long number) => null;
            public static string Text(string left, string right) => left;
            public static Pair Value(int number) => default;
            public static Old Typed<T>(int number) => null;
            internal static Old Hidden(int number) => null;
            private class Inner { public static Old Number(int number) => null; }
            public class Visible { public static Old Number(int number) => null; }
        }
        public class Instances { public Old Number(int number) => null; }
        public class Typed<T> { public static Old Number(int number) => null; }
        internal class NotPublic { public static Old Number(int number) => null; }
        """;

    private readonly ImmutableDictionary<string, ManagedAssembly> _assemblies;
    private readonly IMetadataCompilationLease _lease;

    public ReplacementProgram()
    {
        var lib = Compile("Lib", Lib, []);
        var reference = MetadataReference.CreateFromImage(lib);
        _assemblies = new[] { ("Lib", lib), ("App", Compile("App", App, [reference])), ("Better", Compile("Better", Better, [reference])) }
            .ToImmutableDictionary(image => image.Item1, image => ManagedAssemblyTestFactory.Parse($"memory/{image.Item1}.dll", image.Item2,
                AssemblyIdentityAliases.Empty, new ValueTypeDefinitionStackKindResolver(), NativeImportReaders.Create()));
        _lease = new MetadataCompilationFactory().Create(_assemblies["App"], _assemblies, ImmutableDictionary<string, string>.Empty, []);
    }

    public bool Disposed { get; private set; }

    public MetadataCompilationSnapshot Snapshot => _lease.Snapshot;

    public CallReplacementMethod Method(string assembly, string type, string name)
    {
        var reader = _assemblies[assembly].Reader;
        var handle = reader.MethodDefinitions.Single(handle => reader.GetMethodDefinition(handle) is var method &&
            reader.GetString(method.Name) == name &&
            reader.GetString(reader.GetTypeDefinition(method.GetDeclaringType()).Name) == type);
        return new(assembly, reader.GetGuid(reader.GetModuleDefinition().Mvid), MetadataTokens.GetToken(handle));
    }

    public CallReplacementMethodDefinition Definition(string assembly, string type, string name) => new(_assemblies[assembly],
        (MethodDefinitionHandle)MetadataTokens.EntityHandle(Method(assembly, type, name).MetadataToken));

    // The offset of App's method's nth call or newobj.
    public int Offset(string method, int index = 0)
    {
        var definition = Definition("App", "App", method);
        var body = definition.Assembly.PortableExecutableReader.GetMethodBody(
            definition.Assembly.Reader.GetMethodDefinition(definition.Handle).RelativeVirtualAddress);
        return new RawCilInstructionReader(new RawCilBranchTargetReader()).Read(body.GetILBytes())
            .Where(instruction => instruction.OpCode == OpCodes.Call || instruction.OpCode == OpCodes.Newobj || instruction.OpCode == OpCodes.Callvirt)
            .ElementAt(index).Offset;
    }

    public CallReplacement Replace(string method, string target, string type = "Better", int index = 0) =>
        new(Method("App", "App", method), Offset(method, index), Method("Better", type, target));

    public ImmutableDictionary<CallReplacementSite, EntityKey> Resolve(params CallReplacement[] replacements)
    {
        var materializations = new MetadataCompilationMaterializationFactory();
        var types = new MetadataTypeRepositoryFactory(materializations);
        return new CallReplacementResolverFactory(
            new MetadataMethodInstanceResolverFactory(materializations,
                new MetadataTypeDefinitionResolverFactory(materializations, new MetadataTypeFinderFactory(materializations)),
                types, new MetadataMethodRepositoryFactory(materializations))).Create(Snapshot).Resolve([.. replacements]);
    }

    public CilMethodBody Body(string method, params CallReplacement[] replacements)
    {
        var snapshot = Snapshot with { CallReplacements = Resolve(replacements) };
        return MetadataCapabilityTestData.MethodBodies(snapshot).ReadMethodBody(
            snapshot.Methods.Single(definition => definition.Key == new EntityKey(new("App"), Method("App", "App", method).MetadataToken)));
    }

    public void Dispose()
    {
        Disposed = true;
        _lease.Dispose();
    }

    private static byte[] Compile(string name, string source, MetadataReference[] references)
    {
        using var output = new MemoryStream();
        var result = CSharpCompilation.Create(name, [CSharpSyntaxTree.ParseText(source)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location), .. references],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release)).Emit(output);
        Assert.True(result.Success, string.Join("; ", result.Diagnostics));
        return output.ToArray();
    }
}
