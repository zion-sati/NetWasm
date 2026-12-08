// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;

namespace NetWasm.Splitting
{
    /// <summary>
    /// Marks a method that takes a piece name and a body and hands them to <see cref="LazyModule.LoadAsync{T}(string, Func{T})"/>,
    /// now or later, so a library can wrap code splitting in its own API (a lazy route, a lazy dialog). The build splits
    /// a call to the marked method as it splits a call to <c>LoadAsync</c>: the argument for
    /// <see cref="PieceParameter"/> must be a constant string and the one for <see cref="BodyParameter"/> a lambda
    /// written at the call.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The body parameter must come right after the piece parameter. Parameters after the body are allowed, such as
    /// a fallback to show while the piece loads.
    /// </para>
    /// <para>
    /// The method must run the body only through <c>LazyModule.LoadAsync</c>, with the same piece name. It may keep
    /// the name and the body and call <c>LoadAsync</c> later, when a route opens, say. If it runs the body any other
    /// way before the piece is loaded, that call throws <see cref="InvalidOperationException"/> in a split build.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// [LazyLoadForwarder(nameof(piece), nameof(body))]
    /// public static LazyView Load(string piece, Func&lt;View&gt; body, View? fallback = null) =&gt;
    ///     new(piece, body, fallback);
    /// </code>
    /// </example>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class LazyLoadForwarderAttribute : Attribute
    {
        /// <summary>Marks a method whose parameters with these names take the piece name and the body.</summary>
        public LazyLoadForwarderAttribute(string pieceParameter, string bodyParameter)
        {
            PieceParameter = pieceParameter;
            BodyParameter = bodyParameter;
        }

        /// <summary>The name of the parameter that takes the piece name.</summary>
        public string PieceParameter { get; }

        /// <summary>The name of the parameter that takes the body, right after the piece parameter.</summary>
        public string BodyParameter { get; }
    }
}
