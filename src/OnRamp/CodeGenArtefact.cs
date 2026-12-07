// Copyright (c) Avanade. Licensed under the MIT License. See https://github.com/Avanade/OnRamp

using OnRamp.Scripts;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OnRamp
{
    /// <summary>
    /// Represents an immutable artefact outcome without retaining generated content.
    /// </summary>
    public sealed class CodeGenArtefact
    {
        /// <summary>
        /// Initializes an artefact outcome, snapshotting the script's gen-once setting and tags.
        /// </summary>
        /// <param name="script">The generator script item.</param>
        /// <param name="fullPath">The target path, including when a pattern match prevented writing it.</param>
        /// <param name="outcome">The processing outcome.</param>
        /// <param name="isSimulation">Whether the run simulated file writes.</param>
        /// <param name="matchedPath">The existing file that prevented gen-once generation, where applicable.</param>
        public CodeGenArtefact(CodeGenScriptItem script, string fullPath, CodeGenOutcome outcome, bool isSimulation = false, string? matchedPath = null)
        {
            Script = script ?? throw new ArgumentNullException(nameof(script));
            FullPath = Path.GetFullPath(fullPath ?? throw new ArgumentNullException(nameof(fullPath)));
            MatchedPath = matchedPath == null ? null : Path.GetFullPath(matchedPath);
            Outcome = outcome;
            IsGenOnce = script.IsGenOnce;
            IsSimulation = isSimulation;
            Tags = Array.AsReadOnly(script.Tags?.Distinct(StringComparer.OrdinalIgnoreCase).ToArray() ?? []);
        }

        /// <summary>
        /// Gets the generator script item.
        /// </summary>
        public CodeGenScriptItem Script { get; }

        /// <summary>
        /// Gets the full target path, including when a pattern match prevented writing it.
        /// </summary>
        public string FullPath { get; }

        /// <summary>
        /// Gets the existing file that prevented gen-once generation; otherwise, <c>null</c>.
        /// </summary>
        public string? MatchedPath { get; }

        /// <summary>
        /// Gets the processing outcome.
        /// </summary>
        public CodeGenOutcome Outcome { get; }

        /// <summary>
        /// Gets whether the script requested gen-once generation.
        /// </summary>
        public bool IsGenOnce { get; }

        /// <summary>
        /// Gets whether the run simulated file writes.
        /// </summary>
        public bool IsSimulation { get; }

        /// <summary>
        /// Gets a read-only snapshot of the script's tags, deduplicated using ordinal case-insensitive comparison.
        /// </summary>
        public IReadOnlyCollection<string> Tags { get; }
    }
}
