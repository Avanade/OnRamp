// Copyright (c) Avanade. Licensed under the MIT License. See https://github.com/Avanade/OnRamp

using System;

namespace OnRamp
{
    /// <summary>
    /// Defines optional run settings without extending the existing generator argument contracts.
    /// </summary>
    public interface ICodeGeneratorRunOptions
    {
        /// <summary>
        /// Gets or sets whether to log every template and its statistics, including gen-once skips.
        /// </summary>
        bool IsVerbose { get; set; }

        /// <summary>
        /// Gets or sets the callback invoked after an artefact is recorded and the generator's artefact hook completes.
        /// </summary>
        Action<CodeGenArtefact>? ArtefactProcessed { get; set; }
    }
}
