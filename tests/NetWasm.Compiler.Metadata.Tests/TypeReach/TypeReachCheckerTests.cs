// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata.TypeNames;
using NetWasm.Compiler.Metadata.TypeReach;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Metadata.Tests.TypeReach;

// A type is reached where the program names it, itself or through the types it names: in code, as a base, as an interface
// or as a type argument. An assembly the program takes nothing from but forwarded types reaches none of its own.
public sealed class TypeReachCheckerTests
{
    // Target is what each case asks about. Around it, Cycle and Back name each other and Target names neither.
    private const string Library = """
        namespace Library;
        public class Target { public Target() { } public static void Use() { } public static int Field; public class Nested { } }
        public interface IMark { }
        public sealed class Direct { public static void Run() => Target.Use(); }
        public sealed class Indirect { public static void Run() => Direct.Run(); }
        public sealed class Derived : Target { }
        public sealed class Generic<T> { public static void Run() { } public static void Run<U>() { } }
        public static class Signature { public static object? Take(Target? target) => null; }
        public sealed class Cycle { public static void Run() => Back.Run(); }
        public sealed class Back { public static void Run() => Cycle.Run(); }
        public sealed class Unused { public static void Run() { Target.Use(); } }
        """;

    [Theory]
    [InlineData("Library.Target.Use();", true)]
    [InlineData("Library.Target.Field = 1;", true)]
    [InlineData("_ = new Library.Target();", true)]
    [InlineData("System.GC.KeepAlive(typeof(Library.Target));", true)]
    [InlineData("Library.Direct.Run();", true)]
    [InlineData("Library.Indirect.Run();", true)]
    [InlineData("_ = new Library.Derived();", true)]
    [InlineData("Library.Generic<Library.Target>.Run();", true)]
    [InlineData("Library.Generic<int>.Run<Library.Target[]>();", true)]
    [InlineData("Library.Generic<int>.Run<int>();", false)]
    [InlineData("Library.Signature.Take(null);", false)]
    [InlineData("Library.Cycle.Run();", false)]
    [InlineData("_ = new Library.Target.Nested();", false)]
    [InlineData("", false)]
    public void FollowsWhatCodeNames(string statement, bool reaches) =>
        Assert.Equal(reaches, Reaches(Library, $"public static class Program {{ public static void Run() {{ {statement} }} }}", "Library.Target"));

    [Fact]
    public void FollowsBasesAndInterfaces()
    {
        Assert.True(Reaches(Library, "public sealed class Program : Library.Target { }", "Library.Target"));
        Assert.True(Reaches(Library, "public sealed class Program : Library.IMark { }", "Library.IMark"));
    }

    [Fact]
    public void TheProgramReachesItsOwnTypes() =>
        Assert.True(Reaches(Library, "public static class Program { } public static class Own { }", "Own"));

    [Fact]
    public void NoTypeIsNoReach()
    {
        using var assets = TestAssets.Create();
        using var lease = MetadataCompilationTestFactory.Load(assets.CompileSource("Program", "public static class Program { }"), [assets.CoreLib]);

        Assert.False(Checker().Reaches(lease.Snapshot, []));
    }

    // The program was compiled when Facade defined Tool. Facade forwards it now, and defines Target.
    [Theory]
    [InlineData("new Facade.Tool()", false)]
    [InlineData("new Facade.Tool.Part()", false)]
    [InlineData("new Facade.Target()", true)]
    public void AForwardedTypeIsWhereItIsDefined(string created, bool reaches)
    {
        const string tool = "namespace Facade { public class Tool { public class Part { } } }";
        const string target = "namespace Facade { public class Target { } }";
        using var assets = TestAssets.Create();
        var before = assets.CompileSource("Facade", tool + target);
        var program = assets.CompileSource("Program", $"public static class Program {{ public static object Run() => {created}; }}", before);
        var core = assets.CompileSource("Core", tool);
        var facade = assets.CompileSource("Facade",
            "[assembly: System.Runtime.CompilerServices.TypeForwardedTo(typeof(Facade.Tool))]" + target, core);
        using var lease = MetadataCompilationTestFactory.Load(program, [assets.CoreLib, core, facade]);

        Assert.Equal(reaches, Checker().Reaches(lease.Snapshot, [Type(lease.Snapshot, "Facade.Target")]));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        using var assets = TestAssets.Create();
        using var lease = MetadataCompilationTestFactory.Load(assets.Application, [assets.Library, assets.CoreLib]);
        Assert.Throws<ArgumentNullException>(() => new TypeReachChecker(null!, Names()));
        Assert.Throws<ArgumentNullException>(() => new TypeReachChecker(Namers(), null!));
        Assert.Throws<ArgumentNullException>(() => Checker().Reaches(null!, []));
        Assert.Throws<ArgumentNullException>(() => Checker().Reaches(lease.Snapshot, null!));
    }

    private static bool Reaches(string library, string program, string target)
    {
        using var assets = TestAssets.Create();
        var reference = assets.CompileSource("Library", library);
        using var lease = MetadataCompilationTestFactory.Load(
            assets.CompileSource("Program", program, reference), [assets.CoreLib, reference]);
        return Checker().Reaches(lease.Snapshot, [Type(lease.Snapshot, target)]);
    }

    private static (ManagedAssembly, TypeDefinitionHandle) Type(MetadataCompilationSnapshot snapshot, string fullName) =>
        snapshot.Assemblies.SelectMany(assembly => assembly.Reader.TypeDefinitions.Select(type => (assembly, type)))
            .Single(pair => Names().Read(pair.assembly, pair.type).Single().FullName == fullName);

    private static TypeReachChecker Checker() => new(Namers(), Names());

    private static TypeNamerReader Namers() =>
        new(new TypeEntityReader(new RawCilInstructionReader(new RawCilBranchTargetReader())), Names());

    private static NamedTypeReader Names() => new(new TypeDefinitionNameReader(), new TypeReferenceIdentityReader());
}
