// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// wasi:tls takes no options, so SslStream refuses a stricter setting it cannot pass on: checking revocation, or TLS 1.3
// without 1.2. The program is built without TLS support, so options SslStream accepts reach the message that says so.
public sealed class TlsOptionsCompilationTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AStricterSettingTheHostWouldNotHearOfIsRefused(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource($"TlsOptions{target}", """
            using System;
            using System.IO;
            using System.Net.Security;
            using System.Security.Authentication;
            using System.Security.Cryptography.X509Certificates;
            using System.Threading.Tasks;
            namespace TlsOptionsFixture;
            public static class EntryPoint
            {
                private static string Outcome(Func<SslStream, Task> authenticate)
                {
                    var tls = new SslStream(new MemoryStream());
                    try
                    {
                        authenticate(tls).GetAwaiter().GetResult();
                        return "authenticated";
                    }
                    catch (PlatformNotSupportedException e)
                    {
                        return tls.IsAuthenticated ? "authenticated" :
                            e.Message.Contains("revoked") ? "revocation" :
                            e.Message.Contains("TLS 1.2") ? "tls13" :
                            e.Message.Contains("NetWasmTlsSupport") ? "accepted" : e.Message;
                    }
                    catch (AuthenticationException)
                    {
                        return "none left";
                    }
                }

                private static string With(X509RevocationMode mode, SslProtocols protocols) =>
                    Outcome(tls => tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
                    {
                        TargetHost = "example.com",
                        CertificateRevocationCheckMode = mode,
                        EnabledSslProtocols = protocols,
                    }));

                public static int Run(int input)
                {
                    if (With(X509RevocationMode.Online, SslProtocols.None) != "revocation") return 1;
                    if (With(X509RevocationMode.Offline, SslProtocols.None) != "revocation") return 2;
                    if (Outcome(tls => tls.AuthenticateAsClientAsync("example.com", null, true)) != "revocation") return 3;
                    if (With(X509RevocationMode.NoCheck, SslProtocols.Tls13) != "tls13") return 4;
                    if (With(X509RevocationMode.NoCheck, SslProtocols.None) != "accepted") return 5;
                    if (With(X509RevocationMode.NoCheck, SslProtocols.Tls12) != "accepted") return 6;
                    if (With(X509RevocationMode.NoCheck, SslProtocols.Tls12 | SslProtocols.Tls13) != "accepted") return 7;
            #pragma warning disable SYSLIB0039
                    if (With(X509RevocationMode.NoCheck, SslProtocols.Tls11) != "none left") return 8;
                    if (With(X509RevocationMode.NoCheck, SslProtocols.Tls11 | SslProtocols.Tls13) != "tls13") return 9;
            #pragma warning restore SYSLIB0039
                    return input + 1;
                }
            }
            """);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "TlsOptionsFixture.EntryPoint",
            "Run", [new("run", "TlsOptionsFixture.EntryPoint", "Run")], Target: target,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0")
        {
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("NetWasm.Net.Security.TlsSupport", false),
        });

        Assert.Equal(42, CompilerTestSupport.ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 41,
            target, result.StaticDataEnd));
    }
}
