using System.Collections.Generic;

using Core.Config.Validation;

using Satellite.ConfigEditor.Handoff;

namespace Satellite.ConfigEditor.Editing
{
    /// <summary>
    /// The words the editor's status line and log use for a validation, and the subtitle
    /// for what was handed over. No WPF, so they can be tested without opening the window.
    /// </summary>
    internal static class EditorStatus
    {
        /// <summary>The header's subtitle: the project's name and folder, or that there is none.</summary>
        internal static string Subtitle(EditorRequest request)
        {
            List<string> parts = new List<string>();

            if (!string.IsNullOrWhiteSpace(request.ProjectName)) parts.Add(request.ProjectName);
            if (!string.IsNullOrWhiteSpace(request.ProjectDirectory)) parts.Add(request.ProjectDirectory);

            return parts.Count == 0 ? "Started without a project" : string.Join("  -  ", parts);
        }

        /// <summary>The status line for a validation: what blocks saving, else what is unsaved or worth a warning.</summary>
        internal static string Summarise(ValidationResult structural, ValidationResult environmental, bool unsaved)
        {
            if (!structural.IsValid)
            {
                ValidationIssue first = structural.Issues[0];

                return structural.Issues.Count == 1
                    ? "Cannot save: " + first
                    : "Cannot save: " + structural.Issues.Count + " problems. First: " + first;
            }

            List<string> parts = new List<string>();

            if (unsaved) parts.Add("Unsaved changes.");

            // Environmental problems are reported and never block. A configuration prepared
            // here for another station is not wrong because a drive is not mapped on this
            // one.
            if (!environmental.IsValid)
            {
                parts.Add(environmental.Issues.Count == 1
                    ? "Warning: " + environmental.Issues[0]
                    : "Warnings: " + environmental.Issues.Count + ". First: " + environmental.Issues[0]);
            }

            if (parts.Count == 0) parts.Add("No problems.");

            return string.Join("  ", parts);
        }

        /// <summary>A validation as one clause of a log line: how many problems, and the first.</summary>
        internal static string Counted(ValidationResult result)
        {
            if (result == null || result.IsValid) return "no problems";

            return result.Issues.Count + (result.Issues.Count == 1 ? " problem" : " problems") +
                   ", first " + result.Issues[0];
        }
    }
}
