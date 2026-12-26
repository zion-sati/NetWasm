// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Dns's Begin methods start a lookup on WASI, so its End methods must give the result, as on desktop.
public sealed class DnsEndMethodCompilationTests
{
    private const string Source = """
        using System;
        using System.Net;
        using System.Net.Sockets;
        using System.Threading.Tasks;
        #pragma warning disable CS0618 // BeginGetHostByName and BeginResolve are obsolete, and still public.
        namespace DnsEndFixture;
        internal static class Program
        {
            public static async Task<int> Main()
            {
                // FromAsync calls the End method once the lookup has completed, as callback code does.
                var addresses = await Task.Factory.FromAsync(Dns.BeginGetHostAddresses, Dns.EndGetHostAddresses, "localhost", null);
                Console.WriteLine("addresses: " + (addresses.Length > 0));
                var entry = await Task.Factory.FromAsync(Dns.BeginGetHostEntry, Dns.EndGetHostEntry, "localhost", null);
                Console.WriteLine("entry: " + (entry.AddressList.Length > 0));
                var byName = await Task.Factory.FromAsync(Dns.BeginGetHostByName, Dns.EndGetHostByName, "localhost", null);
                Console.WriteLine("by name: " + (byName.AddressList.Length > 0));
                var resolved = await Task.Factory.FromAsync(Dns.BeginResolve, Dns.EndResolve, "localhost", null);
                Console.WriteLine("resolve: " + (resolved.AddressList.Length > 0));

                try
                {
                    await Task.Factory.FromAsync(Dns.BeginGetHostEntry, Dns.EndGetHostEntry, "no-such-host.invalid", null);
                    Console.WriteLine("failed lookup: resolved");
                }
                catch (SocketException)
                {
                    Console.WriteLine("failed lookup: socket exception");
                }

                Console.WriteLine("null: " + Null(() => Dns.EndGetHostAddresses(null!)) + Null(() => Dns.EndGetHostEntry(null!))
                    + Null(() => Dns.EndGetHostByName(null!)) + Null(() => Dns.EndResolve(null!)));
                return 0;
            }

            private static string Null(Func<object> end)
            {
                try { end(); return "accepted "; }
                catch (ArgumentNullException exception) { return exception.ParamName + " "; }
            }
        }
        """;

    private const string Expected = """
        addresses: True
        entry: True
        by name: True
        resolve: True
        failed lookup: socket exception
        null: asyncResult asyncResult asyncResult asyncResult

        """;

    [Fact]
    public async Task EachEndMethodGivesWhatItsBeginMethodStarted()
    {
        using var assets = TestAssets.Create();
        var assembly = ManagedExecutableAsyncMainCompilationTests.CompileExecutable(assets, true, Source);
        var component = await ManagedExecutableAsyncMainCompilationTests.PackageProgram(
            assets, assembly, ManagedExecutableCompletionShape.Asynchronous);

        var (exitCode, output, error) = await ManagedExecutableAsyncMainCompilationTests.RunWasmtimeWithOutput(
            assets.Root, "-S", "inherit-network,allow-ip-name-lookup", component);

        Assert.True(exitCode == 0, $"exit code {exitCode}: {output}{error}");
        Assert.Equal(Expected, output.Replace(" \n", "\n"));
    }
}
