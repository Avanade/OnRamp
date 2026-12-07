// Copyright (c) Avanade. Licensed under the MIT License. See https://github.com/Avanade/OnRamp

using OnRamp.Config;
using System.Collections.Generic;

namespace OnRamp
{
    /// <summary>
    /// Represents the statistics from a <see cref="CodeGenerator"/>.
    /// </summary>
    public class CodeGenStatistics
    {
        private readonly List<CodeGenArtefact> _artefacts = [];

        /// <summary>
        /// Initializes generation statistics and their read-only artefact view.
        /// </summary>
        public CodeGenStatistics() => Artefacts = _artefacts.AsReadOnly();

        /// <summary>
        /// Gets processed artefacts in generation order.
        /// </summary>
        public IReadOnlyList<CodeGenArtefact> Artefacts { get; }

        /// <summary>
        /// Gets or sets the number of artefacts skipped because of gen-once generation.
        /// </summary>
        public int GenOnceSkippedCount { get; set; }

        /// <summary>
        /// Gets or sets whether this script's default template header has been logged.
        /// </summary>
        internal bool HasLoggedScriptHeader { get; set; }

        /// <summary>
        /// Records a processed artefact and increments its corresponding outcome count.
        /// </summary>
        internal void AddArtefact(CodeGenArtefact artefact)
        {
            _artefacts.Add(artefact);
            switch (artefact.Outcome)
            {
                case CodeGenOutcome.Created: CreatedCount++; break;
                case CodeGenOutcome.Updated: UpdatedCount++; break;
                case CodeGenOutcome.NotChanged: NotChangedCount++; break;
                case CodeGenOutcome.GenOnceSkipped: GenOnceSkippedCount++; break;
            }
        }

        /// <summary>
        /// Gets the overall created (new) artefact count.
        /// </summary>
        public int CreatedCount { get; set; }

        /// <summary>
        /// Gets the overall updated (changed) artefact count.
        /// </summary>
        public int UpdatedCount { get; set; }

        /// <summary>
        /// Gets the overall not changed count (neither created or updated).
        /// </summary>
        public int NotChangedCount { get; set; }

        /// <summary>
        /// Gets the overall lines of code count.
        /// </summary>
        public int LinesOfCodeCount { get; set; }

        /// <summary>
        /// Gets or sets the elapsed milliseconds.
        /// </summary>
        /// <summary>A <c>null</c> indicates that the value has not been set.</summary>
        public long? ElapsedMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the <see cref="CodeGeneratorArgsBase.ConfigFileName"/> <see cref="IRootConfig"/> instance.
        /// </summary>
        public IRootConfig? RootConfig { get; set; }

        /// <summary>
        /// Adds other <paramref name="stats"/> to this instance.
        /// </summary>
        /// <param name="stats">The other <see cref="CodeGenStatistics"/>.</param>
        public void Add(CodeGenStatistics stats)
        {
            _artefacts.AddRange(stats._artefacts);

            CreatedCount += stats.CreatedCount;
            UpdatedCount += stats.UpdatedCount;
            NotChangedCount += stats.NotChangedCount;
            GenOnceSkippedCount += stats.GenOnceSkippedCount;
            LinesOfCodeCount += stats.LinesOfCodeCount;

            if (stats.ElapsedMilliseconds != null)
            {
                if (ElapsedMilliseconds == null)
                    ElapsedMilliseconds = stats.ElapsedMilliseconds;
                else
                    ElapsedMilliseconds += stats.ElapsedMilliseconds;
            }
        }

        /// <summary>
        /// Provides a formatted <see cref="string"/> representation.
        /// </summary>
        /// <returns>A formatted <see cref="string"/> representation.</returns>
        public override string ToString() => $"[Files: Unchanged = {NotChangedCount}, Updated = {UpdatedCount}, Created = {CreatedCount}{SkippedSummary}]";

        /// <summary>
        /// Gets the optional gen-once skip count for formatted statistics.
        /// </summary>
        private string SkippedSummary => GenOnceSkippedCount == 0 ? string.Empty : $", GenOnceSkipped = {GenOnceSkippedCount}";

        /// <summary>
        /// Provides a summary formatted <see cref="string"/> representation.
        /// </summary>
        /// <returns>A summary formatted <see cref="string"/> representation.</returns>
        public string ToSummaryString() => $"[{ElapsedMilliseconds?.ToString() ?? "-"}ms, Files: Unchanged = {NotChangedCount}, Updated = {UpdatedCount}, Created = {CreatedCount}{SkippedSummary}, TotalLines = {LinesOfCodeCount}]";
    }
}