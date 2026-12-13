// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.JavaScript;
using System.Threading.Tasks;

namespace NetWasm.Splitting
{
    /// <summary>
    /// Runs code that a build with code splitting (<c>NetWasmCodeSplitting</c>) moves into a lazily loaded piece,
    /// as JavaScript's <c>import()</c> loads a module on first use. The whole program is still compiled as one closed
    /// world; the build then cuts the code only <paramref name="body"/> reaches into the piece the name names, which
    /// the host downloads, checks against its digest and links the first time the piece is needed. Without code
    /// splitting each call runs its body, so the same code builds and runs everywhere.
    /// </summary>
    /// <remarks>
    /// The piece name must be a constant string and the body a lambda written at the call, here or at a call to a
    /// method marked with <see cref="LazyLoadForwarderAttribute"/>. A call that passes on a name and a body it was
    /// given is not a split point itself, and the build says nothing about it. The build reports
    /// NW1022 for a call it cannot split, and that call's code stays in the main module.
    /// </remarks>
    public static class LazyModule
    {
        /// <summary>Whether this program was built with code splitting, so pieces load from the host.</summary>
        public static bool IsSplit => LazyModuleHost.IsSupported;

        /// <summary>Loads the piece, then runs <paramref name="body"/> and gives its result.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static async Task<T> LoadAsync<T>(string piece, Func<T> body)
        {
            ArgumentNullException.ThrowIfNull(body);
            await LazyModuleHost.EnsureLoadedAsync(piece);
            return body();
        }

        /// <summary>Loads the piece, then runs <paramref name="body"/>.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static async Task LoadAsync(string piece, Action body)
        {
            ArgumentNullException.ThrowIfNull(body);
            await LazyModuleHost.EnsureLoadedAsync(piece);
            body();
        }

        /// <summary>Loads the piece, then runs the asynchronous <paramref name="body"/> and gives its result.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static async Task<T> LoadAsync<T>(string piece, Func<Task<T>> body)
        {
            ArgumentNullException.ThrowIfNull(body);
            await LazyModuleHost.EnsureLoadedAsync(piece);
            return await body();
        }

        /// <summary>Loads the piece, then runs the asynchronous <paramref name="body"/>.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static async Task LoadAsync(string piece, Func<Task> body)
        {
            ArgumentNullException.ThrowIfNull(body);
            await LazyModuleHost.EnsureLoadedAsync(piece);
            await body();
        }

        /// <summary>
        /// Starts loading the piece without running anything from it, for example when the pointer moves over a
        /// link to a lazily loaded page. Completes when the piece is ready; without code splitting, at once.
        /// </summary>
        public static Task PreloadAsync(string piece) => LazyModuleHost.EnsureLoadedAsync(piece);
    }

    // The host side of code splitting: the JavaScript host fetches a piece, checks its SHA-256 against the deployment
    // manifest and links it into the running program. Without code splitting the compiler folds IsSupported to false,
    // so none of this is in the program.
    internal static class LazyModuleHost
    {
        private const string Module = "netwasm.host.v1";

        [FeatureSwitchDefinition("NetWasm.Splitting.IsSupported")]
        internal static bool IsSupported => AppContext.TryGetSwitch("NetWasm.Splitting.IsSupported", out var enabled) && enabled;

        internal static Task EnsureLoadedAsync(string piece)
        {
            ArgumentException.ThrowIfNullOrEmpty(piece);
            // Without code splitting the switch folds this to a completed task, and nothing below is in the program.
            if (!IsSupported)
            {
                return Task.CompletedTask;
            }
            // A piece already linked runs its body without waiting for a turn of the host's event loop, and once this
            // program has seen it linked, without asking the host again.
            if (WasSeenLoaded(piece))
            {
                return Task.CompletedTask;
            }
            if (IsLoaded(piece))
            {
                SeenLoaded(piece);
                return Task.CompletedTask;
            }
            return LoadFromHostAsync(piece);
        }

        // The pieces this program has seen linked; a linked piece stays linked. A program has few pieces, so a list.
        private static string[] s_seenLoaded = [];
        private static int s_seenLoadedCount;

        private static bool WasSeenLoaded(string piece)
        {
            for (var index = 0; index < s_seenLoadedCount; index++)
            {
                // Ordinal; a StringComparison overload would reach culture-aware comparison too.
                if (s_seenLoaded[index] == piece)
                {
                    return true;
                }
            }
            return false;
        }

        private static void SeenLoaded(string piece)
        {
            if (s_seenLoadedCount == s_seenLoaded.Length)
            {
                Array.Resize(ref s_seenLoaded, Math.Max(4, s_seenLoaded.Length * 2));
            }
            s_seenLoaded[s_seenLoadedCount++] = piece;
        }

        private static async Task LoadFromHostAsync(string piece)
        {
            await Load(piece);
            if (!IsLoaded(piece))
            {
                // The host's fault, not the program's: it completed the load without linking the piece.
                throw new InvalidOperationException(
                    "The host completed loading lazily loaded piece '" + piece + "' without linking it.");
            }
            if (!WasSeenLoaded(piece))
            {
                SeenLoaded(piece);
            }
        }

        // Whether the host has linked the piece.
        [JSImport("split_is_loaded", Module)]
        private static extern bool IsLoaded(string piece);

        // Fetches, checks and links the piece and completes with its number; one fetch serves concurrent loads of a
        // piece, and a failed load leaves the piece unloaded, so a later call tries again.
        [JSImport("split_load", Module)]
        private static extern Task<int> Load(string piece);

        // Never called: the compiler's code-splitting partition analysis puts a call to it in place of a lazily loaded
        // piece's lambda, to ask what runs while the piece is not loaded. Its value is unknown to the analysis, so the
        // code after the lambda's call still runs there.
        private static object? s_unknown;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static object? Unknown()
        {
            var value = s_unknown;
            s_unknown = value;
            return value;
        }

        // The main module's stand-in for a function of a piece calls this, with the piece's number, when the piece is
        // not linked yet, then traps. The closed-world analysis that cut the pieces makes that unreachable in a correct
        // program, and the program cannot go on: a caller of a moved method that never allocates may hold references
        // the collector does not see, so nothing on this path may allocate or run the program's handlers. The host
        // names the piece and returns; the stand-in's trap, which no catch or finally sees, stops the program. Nothing
        // calls this in IL: the compiler keeps it in every build that loads a piece. A JSImport has no function of its
        // own (each call site calls the host), so this method is the function the stand-ins call.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void NotLoaded(int piece) => ReportNotLoaded(piece);

        // Names the piece the build numbered `piece` and returns; it never fails.
        [JSImport("split_not_loaded", Module)]
        private static extern void ReportNotLoaded(int piece);
    }
}
