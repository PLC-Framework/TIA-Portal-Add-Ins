namespace AddIn.Shared.Adapters
{
    /// <summary>
    /// What came of writing one object: how many files, and what did not come out.
    ///
    /// **Partly is its own answer**, and that is the point of the type. A block whose
    /// SimaticML was written and whose source TIA refused is neither a success nor a failure,
    /// and reporting it as either would mislead somebody reading the export as a backup.
    /// </summary>
    public sealed class ExportOutcome
    {
        private ExportOutcome(int files, string problem)
        {
            Files = files;
            Problem = problem;
        }

        /// <summary>How many files were written.</summary>
        public int Files { get; }

        /// <summary>What did not come out, naming the formats. Null when everything did.</summary>
        public string Problem { get; }

        /// <summary>Nothing at all came out. Named <c>Is</c>- so the factory below can keep the verb.</summary>
        public bool IsRefused => Files == 0;

        public static ExportOutcome Written(int files) => new ExportOutcome(files, null);

        public static ExportOutcome Partly(int files, string problem) =>
            files == 0 ? Refused(problem) : new ExportOutcome(files, problem);

        public static ExportOutcome Refused(string problem) =>
            new ExportOutcome(0, problem ?? "It could not be exported.");
    }
}
