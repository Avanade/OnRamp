// Copyright (c) Avanade. Licensed under the MIT License. See https://github.com/Avanade/OnRamp

namespace OnRamp
{
    /// <summary>
    /// Describes the result of processing a generated artefact.
    /// </summary>
    public enum CodeGenOutcome
    {
        /// <summary>
        /// The existing file already has the generated content.
        /// </summary>
        NotChanged,

        /// <summary>
        /// A new file was created, or would be created during simulation.
        /// </summary>
        Created,

        /// <summary>
        /// An existing file was updated, or would be updated during simulation.
        /// </summary>
        Updated,

        /// <summary>
        /// An existing file or pattern match prevented gen-once generation.
        /// </summary>
        GenOnceSkipped
    }
}
