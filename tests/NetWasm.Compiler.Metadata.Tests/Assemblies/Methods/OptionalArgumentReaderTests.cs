// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies.Methods;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Methods;

public sealed class OptionalArgumentReaderTests
{
    [Fact]
    public void ACallMayLeaveOutNoOrOptionalArgumentsAlone()
    {
        using var source = CompiledAssembly.Of("""
            public class Rows
            {
                public void None() { }
                [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
                public bool Optional(int first = 1, string? second = null) => true;
                public void Some(int first, int second = 1) { }
                public void Required(int first) { }
            }
            """);
        using var assembly = source.Parse();
        var metadata = new MetadataCompilationSnapshot([assembly], assembly.Identity, [.. assembly.Types.Values], [.. assembly.Methods.Values], []);
        var reader = new OptionalArgumentReader();

        Assert.Equal(["None", "Optional"], metadata.Methods.Where(static method => method.Name is not ".ctor")
            .Where(method => reader.Read(metadata, method)).Select(static method => method.Name));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(null!, metadata.Methods[0]));
        Assert.Throws<ArgumentNullException>("method", () => reader.Read(metadata, null!));
    }
}
